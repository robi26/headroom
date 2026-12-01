using Bunit;
using Headroom.Core.Audio;
using Headroom.Core.Training;
using Headroom.Web.Components;
using Headroom.Web.Pages;
using Headroom.Web.Tests.Fakes;
using Headroom.Web.Training;
using Microsoft.Extensions.DependencyInjection;

namespace Headroom.Web.Tests;

public class RingOutTrainingTests : WebTestContext
{
    private readonly ManualClock _clock = new();

    public RingOutTrainingTests() => Services.AddSingleton<TimeProvider>(_clock);

    private TrainingService Training => Services.GetRequiredService<TrainingService>();

    private FakePlot Plot => Engine.Plots[^1];

    private async Task<RingOutSession> GivenSessionAsync(int level = 1)
    {
        GivenListeningSetup();
        return await Training.StartRingOutAsync(RingOutCatalog.Level(level), track: null, seed: 5);
    }

    /// <summary>Moves the notch on the plot, as dragging or the arrow keys do.</summary>
    private Task MoveNotchAsync(IRenderedComponent<RingOutTraining> cut, RingOutSession session, double hz) =>
        cut.InvokeAsync(() => Plot.Listener!.OnBandChangedAsync(0, RingOutSession.Notch(session.Level, hz, 0), final: false));

    /// <summary>Presses Play and waits until the ring is on its way (the toggle runs in the command queue).</summary>
    private void StartPlayback(IRenderedComponent<RingOutTraining> cut)
    {
        cut.Find("#exercise-play").Click();
        cut.WaitForAssertion(() => Assert.NotNull(Engine.Ring), TimeSpan.FromSeconds(5));
    }

    /// <summary>Moves the clock past the ring's start, on the renderer.</summary>
    private Task RingForAsync(IRenderedComponent<RingOutTraining> cut, RingOutSession session, double seconds) =>
        cut.InvokeAsync(() => _clock.Advance(session.Current.DelaySeconds + seconds));

    private static void Cut(IRenderedComponent<RingOutTraining> cut)
    {
        cut.WaitForState(() => cut.FindAll("#cut:not([disabled])").Count == 1, TimeSpan.FromSeconds(5));
        cut.Find("#cut").Click();
    }

    /// <summary>Clicks Next once it is enabled, like a person.</summary>
    private static void ClickNextWhenReady(IRenderedComponent<RingOutTraining> cut)
    {
        cut.WaitForState(() => cut.FindAll("#next:not([disabled])").Count == 1, TimeSpan.FromSeconds(5));
        cut.Find("#next").Click();
    }

    [Fact]
    public async Task The_notch_starts_at_0_dB_away_from_the_ring_with_gain_and_q_locked_and_nothing_rings_before_play()
    {
        var session = await GivenSessionAsync();
        var cut = Render<RingOutTraining>();

        Assert.Equal([session.Current.NotchStart], Engine.Chain);
        Assert.Equal(0, Plot.InitialBands[0].GainDb);
        Assert.Equal((true, true, true, false), (Plot.Options.Editable, Plot.Options.LockGain, Plot.Options.LockQ, Plot.Options.ShowB));
        Assert.Null(Engine.Ring);
        Assert.True(cut.Find("#cut").HasAttribute("disabled"));
    }

    [Fact]
    public async Task Play_sets_off_the_ring_with_the_level_s_envelope()
    {
        var session = await GivenSessionAsync(3);
        var cut = Render<RingOutTraining>();

        StartPlayback(cut);

        var q = session.Current;
        Assert.Equal(new RingSpec(q.FrequencyHz, q.DelaySeconds, -42, 1.5, RingOutLevel.MaxDb), Engine.Ring);
        cut.WaitForAssertion(() => Assert.Contains("3 cuts left", cut.Markup, StringComparison.Ordinal));
    }

    [Fact]
    public async Task Sweeping_the_notch_across_the_ring_does_not_answer_anything()
    {
        // The flaw this design fixes: sweeping used to pull the ring the moment the notch passed it.
        var session = await GivenSessionAsync();
        var cut = Render<RingOutTraining>();
        StartPlayback(cut);
        await RingForAsync(cut, session, 2);
        var ring = session.Current.FrequencyHz;

        foreach (var hz in new[] { 60, 120, 250, ring / 1.05, ring, ring * 1.05, 2000, 8000, 12000 })
        {
            await MoveNotchAsync(cut, session, hz);
        }

        var onRing = (int)Math.Round(Core.Frequencies.LogScale.AudibleFrequencies.ToUnit(ring) * 1000);
        cut.Find("#notch-freq").Input(onRing.ToString(System.Globalization.CultureInfo.InvariantCulture));

        Assert.Empty(cut.FindAll("#verdict-title"));
        Assert.False(session.IsCurrentAnswered);
        Assert.Equal(session.Current.FrequencyHz, Engine.Ring?.FrequencyHz);
        Assert.All(Engine.Chain, band => Assert.Equal(0, band.GainDb));
    }

    [Fact]
    public async Task A_cut_on_the_ring_pulls_it_and_fast_is_full_points()
    {
        var session = await GivenSessionAsync();
        var cut = Render<RingOutTraining>();
        StartPlayback(cut);
        await RingForAsync(cut, session, 3);
        var ring = session.Current.FrequencyHz;

        await MoveNotchAsync(cut, session, ring * 1.1);
        Cut(cut);

        cut.WaitForAssertion(() => Assert.Equal("Pulled in 3.0 s", cut.Find("#verdict-title").TextContent));
        Assert.Equal("ring-stop", Engine.Calls.Last(c => c.StartsWith("ring", StringComparison.Ordinal)));
        var stored = Assert.Single(Progress.RingOutResults);
        Assert.Equal((true, 3.0, 10, ring), (stored.Pulled, stored.Seconds, stored.Points, stored.RingHz));
        Assert.Equal([ring * 1.1], stored.Cuts);
        Assert.True(Plot.Options.ShowB);
    }

    [Fact]
    public async Task A_cut_off_the_ring_is_undone_costs_points_and_the_ring_keeps_growing()
    {
        var session = await GivenSessionAsync();
        var cut = Render<RingOutTraining>();
        StartPlayback(cut);
        await RingForAsync(cut, session, 2);
        var ring = session.Current.FrequencyHz;

        await MoveNotchAsync(cut, session, ring * 2);
        Cut(cut);

        cut.WaitForAssertion(() => Assert.Contains("the ring is still there. 2 cuts left.", cut.Markup, StringComparison.Ordinal));
        Assert.Empty(cut.FindAll("#verdict-title"));
        Assert.Equal(ring, Engine.Ring?.FrequencyHz);
        Assert.Empty(Progress.RingOutResults);

        await MoveNotchAsync(cut, session, ring);
        Cut(cut);
        cut.WaitForAssertion(() => Assert.StartsWith("Pulled", cut.Find("#verdict-title").TextContent, StringComparison.Ordinal));
        Assert.Equal((1, 6), (session.ScoreAt(0)!.Misses, session.ScoreAt(0)!.Points));
        Assert.Contains(Plot.Options.Markers!, m => m.Label.StartsWith("Cut", StringComparison.Ordinal) && Math.Abs(m.FrequencyHz - (ring * 2)) < 0.01);
    }

    [Fact]
    public async Task Three_misses_end_the_ring_as_missed()
    {
        var session = await GivenSessionAsync();
        var cut = Render<RingOutTraining>();
        StartPlayback(cut);
        await RingForAsync(cut, session, 2);
        await MoveNotchAsync(cut, session, session.Current.FrequencyHz * 3);

        Cut(cut);
        Cut(cut);
        cut.WaitForAssertion(() => Assert.Contains("the ring is still there. 1 cut left.", cut.Markup, StringComparison.Ordinal));
        Cut(cut);

        cut.WaitForAssertion(() => Assert.Equal("Missed", cut.Find("#verdict-title").TextContent));
        Assert.Null(Engine.Ring);
        Assert.Equal((false, 0, 3), (Progress.RingOutResults[0].Pulled, Progress.RingOutResults[0].Points, Progress.RingOutResults[0].Cuts!.Count));
    }

    [Fact]
    public async Task A_cut_before_the_ring_starts_counts_as_a_miss()
    {
        var session = await GivenSessionAsync();
        var cut = Render<RingOutTraining>();
        StartPlayback(cut);
        await MoveNotchAsync(cut, session, session.Current.FrequencyHz);

        Cut(cut);

        cut.WaitForAssertion(() => Assert.Contains("Nothing was ringing yet. 2 cuts left.", cut.Markup, StringComparison.Ordinal));
        Assert.False(session.IsCurrentAnswered);
    }

    [Fact]
    public async Task Enter_cuts_and_then_moves_on()
    {
        var session = await GivenSessionAsync();
        var cut = Render<RingOutTraining>();
        StartPlayback(cut);
        await RingForAsync(cut, session, 1);
        await MoveNotchAsync(cut, session, session.Current.FrequencyHz);
        var shortcuts = cut.FindComponent<KeyboardShortcuts>().Instance;

        await cut.InvokeAsync(() => shortcuts.OnShortcut("Enter"));
        cut.WaitForAssertion(() => Assert.StartsWith("Pulled", cut.Find("#verdict-title").TextContent, StringComparison.Ordinal));
        cut.WaitForState(() => cut.FindAll("#next:not([disabled])").Count == 1);
        await cut.InvokeAsync(() => shortcuts.OnShortcut("Enter"));

        cut.WaitForAssertion(() => Assert.Contains("Ring 2 of 5", cut.Markup, StringComparison.Ordinal));
    }

    [Fact]
    public async Task Giving_up_scores_nothing()
    {
        var session = await GivenSessionAsync();
        var cut = Render<RingOutTraining>();
        StartPlayback(cut);

        cut.Find("#give-up").Click();

        cut.WaitForAssertion(() => Assert.Equal("Missed", cut.Find("#verdict-title").TextContent));
        Assert.Equal((false, 0), (Progress.RingOutResults[0].Pulled, Progress.RingOutResults[0].Points));
        Assert.True(session.IsCurrentAnswered);
    }

    [Fact]
    public async Task A_ring_nobody_pulls_is_missed_after_the_timeout()
    {
        var session = await GivenSessionAsync();
        var cut = Render<RingOutTraining>();
        StartPlayback(cut);

        await RingForAsync(cut, session, RingOutLevel.Timeout.TotalSeconds - 1);
        Assert.Empty(cut.FindAll("#verdict-title"));
        await cut.InvokeAsync(() => _clock.Advance(1));

        cut.WaitForAssertion(() => Assert.Equal("Missed", cut.Find("#verdict-title").TextContent));
        Assert.Null(Engine.Ring);
    }

    [Fact]
    public async Task After_the_answer_the_ring_can_be_heard_with_and_without_the_notch()
    {
        var session = await GivenSessionAsync();
        var cut = Render<RingOutTraining>();
        StartPlayback(cut);
        await RingForAsync(cut, session, 1);
        await MoveNotchAsync(cut, session, session.Current.FrequencyHz);
        Cut(cut);

        cut.WaitForState(() => cut.FindAll("#replay-ring").Count == 1);
        cut.Find("#replay-ring").Click();
        cut.WaitForAssertion(() =>
        {
            Assert.Equal(0, Engine.Chain[0].GainDb);
            Assert.Equal(session.Current.FrequencyHz, Engine.Ring?.FrequencyHz);
        });

        cut.Find("#replay-notched").Click();
        cut.WaitForAssertion(() => Assert.Equal(RingOutLevel.NotchGainDb, Engine.Chain[0].GainDb));
    }

    [Fact]
    public async Task Two_quick_clicks_on_play_play_and_stop_in_order()
    {
        var session = await GivenSessionAsync();
        var cut = Render<RingOutTraining>();
        Engine.PlayGate = new TaskCompletionSource();

        cut.Find("#exercise-play").Click();
        cut.Find("#exercise-play").Click();
        Engine.PlayGate.SetResult();

        cut.WaitForAssertion(() => Assert.Equal("Play", cut.Find("#exercise-play").GetAttribute("aria-label")));
        Assert.Null(Engine.Ring);
        Assert.Equal(["play", $"ring:{session.Current.FrequencyHz}", "stop"], Engine.Calls.SkipWhile(c => c != "play"));
    }

    [Fact]
    public async Task Next_twice_in_a_row_moves_on_only_once()
    {
        var session = await GivenSessionAsync();
        var cut = Render<RingOutTraining>();
        StartPlayback(cut);
        await RingForAsync(cut, session, 1);
        await MoveNotchAsync(cut, session, session.Current.FrequencyHz);
        Cut(cut);
        var shortcuts = cut.FindComponent<KeyboardShortcuts>().Instance;
        cut.WaitForState(() => cut.FindAll("#next:not([disabled])").Count == 1);
        Engine.StopRingGate = new TaskCompletionSource();

        var first = cut.InvokeAsync(() => shortcuts.OnShortcut("Enter"));
        var second = cut.InvokeAsync(() => shortcuts.OnShortcut("Enter"));
        Engine.StopRingGate.SetResult();
        await Task.WhenAll(first, second);

        cut.WaitForAssertion(() => Assert.Equal(1, session.CurrentIndex));
        Assert.Contains("Ring 2 of 5", cut.Markup, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Five_rings_end_in_a_summary()
    {
        var session = await GivenSessionAsync();
        var cut = Render<RingOutTraining>();
        StartPlayback(cut);

        for (var i = 0; i < session.QuestionCount; i++)
        {
            cut.WaitForAssertion(() => Assert.Equal(session.Current.FrequencyHz, Engine.Ring?.FrequencyHz));
            await RingForAsync(cut, session, 2);
            await MoveNotchAsync(cut, session, session.Current.FrequencyHz);
            Cut(cut);
            ClickNextWhenReady(cut);
        }

        cut.WaitForAssertion(() => Assert.Contains("5 of 5 rings pulled", cut.Markup, StringComparison.Ordinal));
        Assert.Contains("Session complete", cut.Markup, StringComparison.Ordinal);
        Assert.True(Progress.Sessions.Single().IsComplete);
    }

    [Fact]
    public async Task A_slow_track_url_does_not_break_the_first_render()
    {
        var song = FakeTrackLibrary.Track("Song");
        Tracks.Tracks.Add(song);
        GivenListeningSetup();
        var session = await Training.StartRingOutAsync(RingOutCatalog.Level(1), song, seed: 5);
        Tracks.UrlGate = new TaskCompletionSource();

        Render<RingOutTraining>();

        Assert.Equal([session.Current.NotchStart], Plot.InitialBands);
        Tracks.UrlGate.SetResult();
    }
}
