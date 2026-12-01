using Bunit;
using Headroom.Core.Audio;
using Headroom.Core.Training;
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

    private static ProcessorSpec NotchAt(double hz) => new(FilterKind.Peaking, hz, RingOutLevel.NotchGainDb, RingOutLevel.NotchQ);

    private Task MoveNotchAsync(IRenderedComponent<RingOutTraining> cut, double hz) =>
        cut.InvokeAsync(() => Plot.Listener!.OnBandChangedAsync(0, NotchAt(hz), final: false));

    /// <summary>Presses Play and waits until the ring is on its way (the toggle runs in the command queue).</summary>
    private void StartPlayback(IRenderedComponent<RingOutTraining> cut)
    {
        cut.Find("#exercise-play").Click();
        cut.WaitForAssertion(() => Assert.NotNull(Engine.Ring), TimeSpan.FromSeconds(5));
    }

    /// <summary>
    /// Clicks Next once it is enabled, like a person: the answer may still be being stored for a moment
    /// (on a busy machine the end of a question can finish after the event returns).
    /// </summary>
    private static void ClickNextWhenReady(IRenderedComponent<RingOutTraining> cut)
    {
        cut.WaitForState(() => cut.FindAll("#next:not([disabled])").Count == 1, TimeSpan.FromSeconds(5));
        cut.Find("#next").Click();
    }

    [Fact]
    public async Task The_notch_starts_away_from_the_ring_with_gain_and_q_locked_and_nothing_rings_before_play()
    {
        var session = await GivenSessionAsync();
        Render<RingOutTraining>();

        Assert.Equal([session.Current.NotchStart], Engine.Chain);
        Assert.Equal([session.Current.NotchStart], Plot.InitialBands);
        Assert.Equal((true, true, true, false), (Plot.Options.Editable, Plot.Options.LockGain, Plot.Options.LockQ, Plot.Options.ShowB));
        Assert.Null(Engine.Ring);
    }

    [Fact]
    public async Task Play_sets_off_the_ring_with_the_level_s_envelope()
    {
        var session = await GivenSessionAsync(2);
        var cut = Render<RingOutTraining>();

        StartPlayback(cut);

        var q = session.Current;
        Assert.Equal(new RingSpec(q.FrequencyHz, q.DelaySeconds, -42, 1.5, RingOutLevel.MaxDb), Engine.Ring);
        cut.WaitForAssertion(() => Assert.Contains("Listen for the ring", cut.Markup, StringComparison.Ordinal));
    }

    [Fact]
    public async Task Hitting_the_ring_pulls_it_and_fast_is_full_points()
    {
        var session = await GivenSessionAsync();
        var cut = Render<RingOutTraining>();
        var ring = session.Current.FrequencyHz;
        StartPlayback(cut);

        _clock.Advance(session.Current.DelaySeconds + 3);
        await MoveNotchAsync(cut, ring * 1.5);
        Assert.Empty(cut.FindAll("#verdict-title"));
        await MoveNotchAsync(cut, ring);

        Assert.Equal("Pulled in 3.0 s", cut.Find("#verdict-title").TextContent);
        Assert.Equal("ring-stop", Engine.Calls.Last(c => c.StartsWith("ring", StringComparison.Ordinal)));
        var stored = Assert.Single(Progress.RingOutResults);
        Assert.Equal((true, 3.0, 10, ring), (stored.Pulled, stored.Seconds, stored.Points, stored.RingHz));
        Assert.Contains(Plot.Options.Markers!, m => m.FrequencyHz == ring);
        Assert.True(Plot.Options.ShowB);
    }

    [Fact]
    public async Task Sweeping_over_the_ring_before_it_sounds_does_not_count()
    {
        var session = await GivenSessionAsync();
        var cut = Render<RingOutTraining>();
        StartPlayback(cut);

        _clock.Advance(session.Current.DelaySeconds / 2);
        await MoveNotchAsync(cut, session.Current.FrequencyHz);

        Assert.Empty(cut.FindAll("#verdict-title"));
    }

    [Fact]
    public async Task Slow_pulls_score_less_and_giving_up_scores_nothing()
    {
        var session = await GivenSessionAsync();
        var cut = Render<RingOutTraining>();
        StartPlayback(cut);
        _clock.Advance(session.Current.DelaySeconds + 9);
        await MoveNotchAsync(cut, session.Current.FrequencyHz);
        Assert.Equal(7, session.ScoreAt(0)!.Points);

        ClickNextWhenReady(cut);
        cut.WaitForAssertion(() => Assert.Equal(session.Questions[1].FrequencyHz, Engine.Ring?.FrequencyHz));
        cut.Find("#give-up").Click();

        cut.WaitForAssertion(() => Assert.Equal("Missed", cut.Find("#verdict-title").TextContent));
        Assert.Equal((false, 0), (Progress.RingOutResults[1].Pulled, Progress.RingOutResults[1].Points));
    }

    [Fact]
    public async Task After_the_answer_the_ring_can_be_heard_with_and_without_the_notch()
    {
        var session = await GivenSessionAsync();
        var cut = Render<RingOutTraining>();
        StartPlayback(cut);
        _clock.Advance(session.Current.DelaySeconds + 1);
        await MoveNotchAsync(cut, session.Current.FrequencyHz);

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
    public async Task The_notch_slider_moves_the_notch_and_can_pull_the_ring()
    {
        var session = await GivenSessionAsync();
        var cut = Render<RingOutTraining>();
        StartPlayback(cut);
        await cut.InvokeAsync(() => _clock.Advance(session.Current.DelaySeconds + 2));
        var position = (int)Math.Round(Core.Frequencies.LogScale.AudibleFrequencies.ToUnit(session.Current.FrequencyHz) * 1000);

        cut.Find("#notch-freq").Input(position.ToString(System.Globalization.CultureInfo.InvariantCulture));

        cut.WaitForAssertion(() => Assert.StartsWith("Pulled", cut.Find("#verdict-title").TextContent, StringComparison.Ordinal));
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
            _clock.Advance(session.Current.DelaySeconds + 2);
            await MoveNotchAsync(cut, session.Current.FrequencyHz);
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

    [Fact]
    public async Task A_notch_already_on_the_ring_pulls_it_as_soon_as_it_starts()
    {
        var session = await GivenSessionAsync();
        var cut = Render<RingOutTraining>();
        StartPlayback(cut);
        await MoveNotchAsync(cut, session.Current.FrequencyHz);
        Assert.Empty(cut.FindAll("#verdict-title"));

        await cut.InvokeAsync(() => _clock.Advance(session.Current.DelaySeconds));

        cut.WaitForAssertion(() => Assert.Equal("Pulled in 0.0 s", cut.Find("#verdict-title").TextContent));
    }

    [Fact]
    public async Task A_ring_nobody_pulls_is_missed_after_the_timeout()
    {
        var session = await GivenSessionAsync();
        var cut = Render<RingOutTraining>();
        StartPlayback(cut);

        await cut.InvokeAsync(() => _clock.Advance(session.Current.DelaySeconds + RingOutLevel.Timeout.TotalSeconds - 1));
        Assert.Empty(cut.FindAll("#verdict-title"));
        await cut.InvokeAsync(() => _clock.Advance(1));

        cut.WaitForAssertion(() => Assert.Equal("Missed", cut.Find("#verdict-title").TextContent));
        Assert.Null(Engine.Ring);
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
        _clock.Advance(session.Current.DelaySeconds + 1);
        await MoveNotchAsync(cut, session.Current.FrequencyHz);
        var shortcuts = cut.FindComponent<Components.KeyboardShortcuts>().Instance;
        cut.WaitForState(() => cut.FindAll("#next:not([disabled])").Count == 1);
        Engine.StopRingGate = new TaskCompletionSource();

        var first = cut.InvokeAsync(() => shortcuts.OnShortcut("Enter"));
        var second = cut.InvokeAsync(() => shortcuts.OnShortcut("Enter"));
        Engine.StopRingGate.SetResult();
        await Task.WhenAll(first, second);

        cut.WaitForAssertion(() => Assert.Equal(1, session.CurrentIndex));
        Assert.Contains("Ring 2 of 5", cut.Markup, StringComparison.Ordinal);
    }
}
