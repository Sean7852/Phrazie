using Phrazie.Core.Enums;
using Phrazie.Desktop.Services;

namespace Phrazie.Tests.Playback;

public class TransitionPoolTests
{
    [Fact]
    public void Defaults_are_fade_out_and_cut_in_for_one_second()
    {
        var pool = new TransitionPoolService();
        Assert.Equal((TransitionType.Fade, 1.0), pool.PickOut());
        Assert.Equal((TransitionType.Cut,  1.0), pool.PickIn());
        Assert.Equal(4, pool.ClipDurationPhrases);
    }

    [Fact]
    public void Only_armed_types_are_picked()
    {
        var pool  = new TransitionPoolService();
        TransitionType[] armed = [TransitionType.Glitch, TransitionType.Strobe];
        pool.SetArmedOut(armed);

        for (int i = 0; i < 200; i++)
            Assert.Contains(pool.PickOut().Type, armed);
    }

    [Fact]
    public void Nothing_armed_falls_back_to_cut()
    {
        var pool = new TransitionPoolService();
        pool.SetArmedOut([]);
        pool.SetArmedIn([]);
        Assert.Equal(TransitionType.Cut, pool.PickOut().Type);
        Assert.Equal(TransitionType.Cut, pool.PickIn().Type);
    }

    [Fact]
    public void Random_duration_stays_inside_min_and_max()
    {
        var pool = new TransitionPoolService();
        pool.SetDuration(isFixed: false, fixedSeconds: 1, min: 0.5, max: 2.0);

        for (int i = 0; i < 500; i++)
        {
            var d = pool.PickOut().Duration;
            Assert.InRange(d, 0.5, 2.0);
        }
    }

    [Fact]
    public void Duration_never_drops_below_50ms()
    {
        var pool = new TransitionPoolService();
        pool.SetDuration(isFixed: true, fixedSeconds: 0, min: 0, max: 0);
        Assert.Equal(0.05, pool.PickOut().Duration);
    }

    [Fact]
    public void Max_greater_than_min_is_not_required()
    {
        // A user can drag min above max; picking must not throw or go negative.
        var pool = new TransitionPoolService();
        pool.SetDuration(isFixed: false, fixedSeconds: 1, min: 3, max: 1);
        Assert.Equal(3, pool.PickOut().Duration);
    }

    [Theory]
    [InlineData(true,  1.5, 0.5, 4.0, 1.5)] // fixed: lookahead is the fixed duration
    [InlineData(false, 1.5, 0.5, 4.0, 4.0)] // random: lookahead is the worst case (max)
    public void Max_out_duration_is_the_worst_case(bool isFixed, double fixedS, double min, double max, double expected)
    {
        var pool = new TransitionPoolService();
        pool.SetDuration(isFixed, fixedS, min, max);
        Assert.Equal(expected, pool.GetMaxOutDuration());
    }
}
