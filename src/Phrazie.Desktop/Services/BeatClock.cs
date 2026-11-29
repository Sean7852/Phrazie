using System.Diagnostics;
using Phrazie.Core.Interfaces;

namespace Phrazie.Desktop.Services;

/// <summary>
/// High-precision BPM phrase clock.
/// Uses Stopwatch (hardware timer) for phase calculation and a background
/// System.Threading.Timer (~16 ms cadence, ≈60 fps) to fire PhaseChanged.
///
/// Phase = 0.0 at every phrase downbeat, approaching 1.0 at phrase end.
/// One phrase = 16 beats (4 bars × 4/4).
///
/// Changing Bpm re-anchors at the current phase — no jump, just a speed change.
/// </summary>
public sealed class BeatClock : IBeatClock
{
    private const int   PhraseBeats  = 16;
    private const int   TickMs       = 16;   // ~62.5 fps

    private readonly Stopwatch _sw    = new();
    private readonly object    _lock  = new();

    private Timer?  _timer;
    private double  _bpm            = 128.0;
    private double  _referencePhase = 0.0;
    private double  _referenceElapsed = 0.0;

    public bool   IsRunning { get; private set; }

    public double Bpm
    {
        get { lock (_lock) return _bpm; }
        set
        {
            lock (_lock)
            {
                _referencePhase   = ComputePhase();
                _referenceElapsed = _sw.Elapsed.TotalSeconds;
                _bpm = Math.Clamp(value, 20.0, 300.0);
            }
        }
    }

    public event Action<double>? PhaseChanged;

    public void Start()
    {
        if (IsRunning) return;
        _sw.Restart();
        lock (_lock)
        {
            _referencePhase   = 0.0;
            _referenceElapsed = 0.0;
        }
        _timer = new Timer(_ => Tick(), null, 0, TickMs);
        IsRunning = true;
    }

    public void Stop()
    {
        _timer?.Dispose();
        _timer = null;
        _sw.Stop();
        IsRunning = false;
    }

    public void Reset()
    {
        lock (_lock)
        {
            _referencePhase   = 0.0;
            _referenceElapsed = _sw.Elapsed.TotalSeconds;
        }
    }

    // ── Tap tempo ──────────────────────────────────────────────────────────

    private const int    MaxTaps       = 8;    // average over the last 8 taps
    private const double TapTimeoutSec = 2.0;  // a longer pause starts a new tap run

    private readonly Stopwatch     _tapSw = Stopwatch.StartNew();
    private readonly List<double>  _taps  = new();

    public double? Tap()
    {
        lock (_lock)
        {
            var now = _tapSw.Elapsed.TotalSeconds;
            if (_taps.Count > 0 && now - _taps[^1] > TapTimeoutSec)
                _taps.Clear();
            _taps.Add(now);
            if (_taps.Count > MaxTaps)
                _taps.RemoveAt(0);

            double? tapped = null;
            if (_taps.Count >= 2)
            {
                var avgInterval = (_taps[^1] - _taps[0]) / (_taps.Count - 1);
                tapped = Math.Round(Math.Clamp(60.0 / avgInterval, 20.0, 300.0), 1);
            }

            // Re-anchor at the current phase, then apply the new tempo.
            var phase = ComputePhaseUnlocked();
            if (tapped is { } bpm) _bpm = bpm;

            // Snap to the nearest beat so this tap lands exactly on it.
            // Bar and phrase position are kept; only the sub-beat offset is corrected.
            if (IsRunning)
                phase = (Math.Round(phase * PhraseBeats) / PhraseBeats) % 1.0;

            _referencePhase   = phase;
            _referenceElapsed = _sw.Elapsed.TotalSeconds;
            return tapped;
        }
    }

    public void Dispose() => Stop();

    private void Tick()
    {
        var phase = ComputePhase();
        PhaseChanged?.Invoke(phase);
    }

    private double ComputePhase()
    {
        lock (_lock) return ComputePhaseUnlocked();
    }

    // Caller must hold _lock.
    private double ComputePhaseUnlocked()
    {
        var elapsed  = _sw.Elapsed.TotalSeconds - _referenceElapsed;
        var beatHz   = _bpm / 60.0;
        var phraseHz = beatHz / PhraseBeats;
        var phase    = (_referencePhase + elapsed * phraseHz) % 1.0;
        return phase < 0.0 ? phase + 1.0 : phase;
    }
}
