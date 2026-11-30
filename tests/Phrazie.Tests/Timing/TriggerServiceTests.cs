using Phrazie.Core.Enums;
using Phrazie.Core.Models;
using Phrazie.Engine.Mock;

namespace Phrazie.Tests.Timing;

/// <summary>
/// Behaviour of scheduling and cancelling. These use real (short) delays, so every wait has a
/// generous timeout to stay reliable on slow CI machines.
/// </summary>
public class TriggerServiceTests
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(10);

    [Fact]
    public async Task Immediate_trigger_fires_and_is_marked_fired()
    {
        using var svc = new MockTriggerService();
        var fired = new TaskCompletionSource<Trigger>(TaskCreationOptions.RunContinuationsAsynchronously);
        svc.TriggerFired += t => fired.TrySetResult(t);

        var trigger = new Trigger { DelayType = TriggerDelayType.Immediate };
        await svc.ScheduleAsync(trigger, 128);

        var result = await fired.Task.WaitAsync(Timeout);
        Assert.Same(trigger, result);
        Assert.Equal(TriggerStatus.Fired, trigger.Status);
        Assert.Null(svc.ActiveTrigger);
    }

    [Fact]
    public async Task Short_seconds_trigger_fires()
    {
        using var svc = new MockTriggerService();
        var fired = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        svc.TriggerFired += _ => fired.TrySetResult();

        await svc.ScheduleAsync(new Trigger { DelayType = TriggerDelayType.Seconds, DelayValue = 0.2 }, 128);

        await fired.Task.WaitAsync(Timeout);
    }

    [Fact]
    public async Task Cancelled_trigger_never_fires()
    {
        using var svc = new MockTriggerService();
        var firedCount = 0;
        svc.TriggerFired += _ => Interlocked.Increment(ref firedCount);

        var trigger = new Trigger { DelayType = TriggerDelayType.Seconds, DelayValue = 0.5 };
        await svc.ScheduleAsync(trigger, 128);
        await svc.CancelAsync();

        await Task.Delay(1_000);
        Assert.Equal(0, firedCount);
        Assert.Equal(TriggerStatus.Cancelled, trigger.Status);
        Assert.Null(svc.ActiveTrigger);
    }

    [Fact]
    public async Task Scheduling_a_new_trigger_replaces_the_pending_one()
    {
        using var svc = new MockTriggerService();
        var fired = new List<Trigger>();
        var second = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

        var first  = new Trigger { DelayType = TriggerDelayType.Seconds, DelayValue = 0.5 };
        var latest = new Trigger { DelayType = TriggerDelayType.Seconds, DelayValue = 0.2 };
        svc.TriggerFired += t => { lock (fired) fired.Add(t); if (t == latest) second.TrySetResult(); };

        await svc.ScheduleAsync(first, 128);
        await svc.ScheduleAsync(latest, 128);

        await second.Task.WaitAsync(Timeout);
        await Task.Delay(700); // past the point where `first` would have fired

        lock (fired) Assert.Equal([latest], fired);
        Assert.Equal(TriggerStatus.Cancelled, first.Status);
    }

    [Fact]
    public async Task Countdown_ticks_while_counting()
    {
        using var svc = new MockTriggerService();
        var ticks = new List<TimeSpan>();
        var fired = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        svc.CountdownTick += r => { lock (ticks) ticks.Add(r); };
        svc.TriggerFired  += _ => fired.TrySetResult();

        await svc.ScheduleAsync(new Trigger { DelayType = TriggerDelayType.Seconds, DelayValue = 1.5 }, 128);
        await fired.Task.WaitAsync(Timeout);

        lock (ticks)
        {
            Assert.NotEmpty(ticks);
            Assert.Equal(TimeSpan.FromSeconds(1.5), ticks[0]);         // first tick reports the full delay
            Assert.True(ticks.SequenceEqual(ticks.OrderByDescending(t => t)), "countdown should only go down");
        }
    }
}
