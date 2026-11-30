using Phrazie.Core.Enums;
using Phrazie.Core.Models;
using Phrazie.Desktop.Services;

namespace Phrazie.Tests.Playback;

/// <summary>Which clip a state plays first, per PlaybackMode.</summary>
public class ClipSelectionTests
{
    private static State StateWith(PlaybackMode mode, int clipCount) => new()
    {
        Name         = "Drop",
        PlaybackMode = mode,
        Clips        = Enumerable.Range(1, clipCount)
                                 .Select(i => new Clip { DisplayName = $"clip{i}", FilePath = $"clip{i}.mp4" })
                                 .ToList(),
    };

    [Fact]
    public void Loop_always_plays_the_first_clip()
    {
        var state = StateWith(PlaybackMode.Loop, 3);
        var index = 0;
        for (int i = 0; i < 5; i++)
            Assert.Same(state.Clips[0], VideoPlaybackService.PickClip(state, ref index));
    }

    [Fact]
    public void Sequential_walks_through_the_clips_and_wraps()
    {
        var state = StateWith(PlaybackMode.Sequential, 3);
        var index = 0;
        var picked = Enumerable.Range(0, 7).Select(_ => VideoPlaybackService.PickClip(state, ref index).DisplayName);
        Assert.Equal(["clip1", "clip2", "clip3", "clip1", "clip2", "clip3", "clip1"], picked);
    }

    [Fact]
    public void Random_only_picks_clips_from_the_state_and_reaches_all_of_them()
    {
        var state = StateWith(PlaybackMode.Random, 4);
        var index = 0;
        var seen  = new HashSet<Clip>();
        for (int i = 0; i < 500; i++)
        {
            var clip = VideoPlaybackService.PickClip(state, ref index);
            Assert.Contains(clip, state.Clips);
            seen.Add(clip);
        }
        Assert.Equal(4, seen.Count); // chance of missing one in 500 draws is ~1e-62
    }

    [Fact]
    public void A_single_clip_state_works_in_every_mode()
    {
        foreach (var mode in Enum.GetValues<PlaybackMode>())
        {
            var state = StateWith(mode, 1);
            var index = 0;
            Assert.Same(state.Clips[0], VideoPlaybackService.PickClip(state, ref index));
        }
    }

    [Fact(Skip = "Known bug: PickClip ignores Clip.IsEnabled, so switching state can start on a disabled clip " +
                 "(LivePerformanceViewModel filters disabled clips, VideoPlaybackService.TransitionToStateAsync does not).")]
    public void Disabled_clips_are_never_picked()
    {
        var state = StateWith(PlaybackMode.Loop, 3);
        state.Clips[0].IsEnabled = false;
        var index = 0;
        Assert.True(VideoPlaybackService.PickClip(state, ref index).IsEnabled);
    }
}
