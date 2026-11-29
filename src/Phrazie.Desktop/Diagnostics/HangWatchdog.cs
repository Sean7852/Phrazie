using System.Diagnostics;
using Avalonia.Threading;

namespace Phrazie.Desktop.Diagnostics;

/// <summary>
/// Detects UI freezes. A background thread pings the Avalonia UI thread twice a second;
/// if no reply arrives for <see cref="HangThreshold"/>, it logs the freeze and writes a
/// memory dump showing exactly where every thread is stuck. It logs again on recovery.
/// </summary>
public static class HangWatchdog
{
    public static TimeSpan HangThreshold { get; set; } = TimeSpan.FromSeconds(5);

    /// <summary>
    /// False until the main window has opened. Start-up is currently slow (LibVLC loads its
    /// plugins on the UI thread), so freezes before then are logged but not dumped — otherwise
    /// every launch would write a dump and push out the ones from real freezes.
    /// </summary>
    public static volatile bool DumpsEnabled;

    private static readonly TimeSpan Interval = TimeSpan.FromMilliseconds(500);

    private static readonly Stopwatch _clock = Stopwatch.StartNew();
    private static long   _lastPongMs;
    private static int    _pingPending;
    private static Thread? _thread;

    public static void Start()
    {
        if (_thread is not null) return;
        Interlocked.Exchange(ref _lastPongMs, _clock.ElapsedMilliseconds);
        _thread = new Thread(Loop) { IsBackground = true, Name = "Phrazie.HangWatchdog" };
        _thread.Start();
        Log.Info("Diagnostics", $"Hang watchdog started (threshold {HangThreshold.TotalSeconds:0}s)");
    }

    private static void Loop()
    {
        var  hangReported = false;
        long hangStartMs  = 0;
        long lastLoopMs   = _clock.ElapsedMilliseconds;

        while (true)
        {
            Thread.Sleep(Interval);
            long now = _clock.ElapsedMilliseconds;

            // If this thread itself was paused (debugger breakpoint, laptop sleep), the whole
            // process was frozen — not a UI hang. Reset instead of reporting a false freeze.
            if (now - lastLoopMs > HangThreshold.TotalMilliseconds / 2)
            {
                Interlocked.Exchange(ref _lastPongMs, now);
                Interlocked.Exchange(ref _pingPending, 0);
                hangReported = false;
                lastLoopMs   = now;
                continue;
            }
            lastLoopMs = now;

            if (Interlocked.Exchange(ref _pingPending, 1) == 0)
            {
                Dispatcher.UIThread.Post(() =>
                {
                    Interlocked.Exchange(ref _lastPongMs, _clock.ElapsedMilliseconds);
                    Interlocked.Exchange(ref _pingPending, 0);
                }, DispatcherPriority.Send);
            }

            long silentMs = now - Interlocked.Read(ref _lastPongMs);

            if (!hangReported && silentMs >= HangThreshold.TotalMilliseconds)
            {
                hangReported = true;
                hangStartMs  = now - silentMs;
                if (DumpsEnabled)
                {
                    Log.Error("Hang", $"UI thread has not responded for {silentMs / 1000.0:0.0}s - writing dump");
                    DumpWriter.TryWrite("hang");
                }
                else
                {
                    Log.Warn("Hang", $"UI thread blocked for {silentMs / 1000.0:0.0}s during start-up (no dump)");
                }
            }
            else if (hangReported && silentMs < Interval.TotalMilliseconds * 2)
            {
                hangReported = false;
                Log.Warn("Hang", $"UI thread recovered after {(now - hangStartMs) / 1000.0:0.0}s");
            }
        }
    }
}
