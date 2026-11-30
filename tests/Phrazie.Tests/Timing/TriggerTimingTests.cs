using Phrazie.Core.Enums;
using Phrazie.Core.Models;
using Phrazie.Desktop.ViewModels;
using Phrazie.Engine.Mock;

namespace Phrazie.Tests.Timing;

/// <summary>
/// The core promise of Phrazie: "Drop in 8 bars" fires exactly 8 bars from now at the current BPM.
/// </summary>
public class TriggerTimingTests
{
    private static Trigger Bars(double bars)       => new() { DelayType = TriggerDelayType.Bars,    DelayValue = bars };
    private static Trigger Seconds(double seconds) => new() { DelayType = TriggerDelayType.Seconds, DelayValue = seconds };

    [Theory]
    // 1 bar = 4 beats; at 120 BPM a beat is 500 ms, so a bar is 2 s.
    [InlineData(120, 1, 2_000)]
    [InlineData(120, 8, 16_000)]
    // 128 BPM, the common house tempo: 8 bars = 32 beats = 15 s.
    [InlineData(128, 8, 15_000)]
    [InlineData(128, 16, 30_000)]
    [InlineData(174, 4, 4 * 4 * 60_000.0 / 174)] // drum & bass
    [InlineData(60, 1, 4_000)]
    public void Bars_delay_matches_tempo(double bpm, double bars, double expectedMs)
    {
        Assert.Equal(expectedMs, MockTriggerService.CalculateDelayMs(Bars(bars), bpm), precision: 6);
    }

    [Fact]
    public void Doubling_bpm_halves_the_bar_delay()
    {
        var at100 = MockTriggerService.CalculateDelayMs(Bars(8), 100);
        var at200 = MockTriggerService.CalculateDelayMs(Bars(8), 200);
        Assert.Equal(at100 / 2, at200, precision: 6);
    }

    [Fact]
    public void Seconds_delay_ignores_bpm()
    {
        Assert.Equal(5_000, MockTriggerService.CalculateDelayMs(Seconds(5), 90));
        Assert.Equal(5_000, MockTriggerService.CalculateDelayMs(Seconds(5), 180));
    }

    [Fact]
    public void Immediate_has_no_delay()
    {
        var t = new Trigger { DelayType = TriggerDelayType.Immediate, DelayValue = 99 };
        Assert.Equal(0, MockTriggerService.CalculateDelayMs(t, 128));
    }

    [Theory]
    [InlineData(TriggerDelayType.Bars,      8, "Drop in 8 bars")]
    [InlineData(TriggerDelayType.Seconds,  30, "Drop in 30s")]
    [InlineData(TriggerDelayType.Immediate, 0, "Drop — Now")]
    [InlineData(TriggerDelayType.Bars,    4.9, "Drop in 4 bars")] // fractional values are truncated for display
    public void Countdown_label(TriggerDelayType type, double value, string expected)
    {
        Assert.Equal(expected, LivePerformanceViewModel.FormatTriggerDescription("Drop", type, value));
    }
}
