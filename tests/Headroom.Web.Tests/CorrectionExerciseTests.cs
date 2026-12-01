using Bunit;
using Headroom.Core.Audio;
using Headroom.Core.Training;
using Headroom.Web.Pages;
using Headroom.Web.Tests.Fakes;
using Headroom.Web.Training;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;

namespace Headroom.Web.Tests;

public class CorrectionExerciseTests : WebTestContext
{
    private TrainingService Training => Services.GetRequiredService<TrainingService>();

    private FakePlot Plot => Engine.Plots[^1];

    private async Task<CorrectionSession> GivenSessionAsync(int level, Storage.TrackInfo? track = null, uint seed = 3)
    {
        GivenListeningSetup();
        return await Training.StartCorrectionAsync(CorrectionCatalog.Level(level), track, seed);
    }

    /// <summary>Moves the user's band onto the exact opposite of the hidden one, as dragging on the plot would.</summary>
    private static Task CorrectPerfectlyAsync(IRenderedComponent<CorrectionExercise> cut, FakePlot plot, CorrectionQuestion question) =>
        cut.InvokeAsync(async () =>
        {
            for (var i = 0; i < question.Hidden.Count; i++)
            {
                await plot.Listener!.OnBandChangedAsync(i, question.Hidden[i] with { GainDb = -question.Hidden[i].GainDb }, final: true);
            }
        });

    [Fact]
    public async Task A_question_plays_hidden_eq_and_your_eq_on_b_and_shows_only_your_curve()
    {
        var session = await GivenSessionAsync(1);
        Render<CorrectionExercise>();
        var question = session.Current;

        Assert.Contains("source:PinkNoise", Engine.Calls);
        Assert.Equal([.. question.Hidden, .. question.Start], Engine.Chain);
        Assert.Equal("monitor:B", Engine.Calls[^1]);
        var options = Plot.Options;
        Assert.Equal((true, false, false, false), (options.Editable, options.ShowA, options.ShowB, options.ShowPrefix));
        Assert.Equal(question.Hidden, options.Prefix);
        Assert.Equal((true, true), (options.LockGain, options.LockQ));
        Assert.Equal(question.Start, Plot.InitialBands);
    }

    [Fact]
    public async Task Changed_plays_the_hidden_eq_alone_and_original_switches_to_a()
    {
        var session = await GivenSessionAsync(2);
        var cut = Render<CorrectionExercise>();
        var question = session.Current;

        cut.Find("#listen-changed").Click();
        Assert.Equal([.. question.Hidden, .. question.Start.Select(b => b with { GainDb = 0 })], Engine.Chain);
        Assert.Equal("monitor:B", Engine.Calls[^1]);

        cut.Find("#listen-original").Click();
        Assert.Equal("monitor:A", Engine.Calls[^1]);
        Assert.Equal((false, true), (Plot.Options.LockGain, Plot.Options.LockQ));
    }

    [Fact]
    public async Task A_perfect_correction_is_scored_stored_and_revealed_with_both_eqs()
    {
        var session = await GivenSessionAsync(1);
        var cut = Render<CorrectionExercise>();
        var question = session.Current;

        await CorrectPerfectlyAsync(cut, Plot, question);
        cut.Find("#check").Click();

        Assert.Equal("Well corrected", cut.Find("#verdict-title").TextContent);
        var options = Plot.Options;
        Assert.Equal((false, false, true), (options.Editable, options.ShowA, options.ShowPrefix));
        var stored = Assert.Single(Progress.CorrectionResults);
        Assert.Equal((10, 10, question.Hidden.Count), (stored.Points, stored.MaxPoints, stored.Hidden.Count));
        Assert.True(stored.RemainingDb < 0.05);
        Assert.Equal((1, 10), (Progress.Sessions.Single().Answered, Progress.Sessions.Single().Points));
    }

    [Fact]
    public async Task Doing_nothing_scores_nothing()
    {
        await GivenSessionAsync(2);
        var cut = Render<CorrectionExercise>();

        cut.Find("#check").Click();

        Assert.Equal("Not corrected yet", cut.Find("#verdict-title").TextContent);
        Assert.Equal(0, Progress.CorrectionResults.Single().Points);
    }

    [Fact]
    public async Task Moving_a_band_while_listening_to_changed_switches_to_corrected()
    {
        var session = await GivenSessionAsync(2);
        var cut = Render<CorrectionExercise>();
        cut.Find("#listen-changed").Click();

        await cut.InvokeAsync(() => Plot.Listener!.OnBandChangedAsync(0, session.Current.Start[0] with { GainDb = 3 }, final: true));

        Assert.Equal("true", cut.Find("#listen-corrected").GetAttribute("aria-pressed"));
        Assert.Contains("+3.0 dB", cut.Find(".readout").TextContent, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Q_has_a_slider_only_on_levels_that_ask_for_it_and_reset_restores_the_start()
    {
        var session = await GivenSessionAsync(3);
        var cut = Render<CorrectionExercise>();

        cut.Find("#correction-q").Input("1000");
        Assert.Equal(EqLimitsMaxQ, Plot.SetBandsCalls[^1].Bands[0].Q);

        cut.Find("#reset-eq").Click();
        Assert.Equal(session.Current.Start, Plot.SetBandsCalls[^1].Bands);
    }

    private static double EqLimitsMaxQ => Core.Eq.EqLimits.MaxQ;

    [Fact]
    public async Task Level_1_has_no_q_slider()
    {
        await GivenSessionAsync(1);
        var cut = Render<CorrectionExercise>();

        Assert.Empty(cut.FindAll("#correction-q"));
        Assert.Contains("(set)", cut.Find(".readout").TextContent, StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_session_on_your_track_plays_it_and_falls_back_to_pink_noise_if_it_was_removed()
    {
        var song = FakeTrackLibrary.Track("Song", gainDb: -4);
        Tracks.Tracks.Add(song);
        await GivenSessionAsync(1, song);
        var cut = Render<CorrectionExercise>();
        Assert.Contains($"source:Clip:{FakeTrackLibrary.UrlOf(song.Id)}:-4", Engine.Calls);
        Assert.Contains("Song", cut.Markup, StringComparison.Ordinal);
        cut.Dispose();

        Tracks.Tracks.Clear();
        Engine.Calls.Clear();
        var again = Render<CorrectionExercise>();

        Assert.Contains("source:PinkNoise", Engine.Calls);
        Assert.Contains("no longer in your library", again.Find("[role=alert]").TextContent, StringComparison.Ordinal);
    }

    [Fact]
    public async Task After_five_questions_the_summary_shows_and_the_next_level_starts()
    {
        var session = await GivenSessionAsync(1);
        var cut = Render<CorrectionExercise>();

        for (var i = 0; i < session.QuestionCount; i++)
        {
            await CorrectPerfectlyAsync(cut, Plot, session.Current);
            cut.Find("#check").Click();
            cut.Find("#next").Click();
        }

        Assert.Contains("Session complete", cut.Markup, StringComparison.Ordinal);
        Assert.Contains("100 %", cut.Find("#summary-title").TextContent, StringComparison.Ordinal);
        Assert.Equal(5, cut.FindAll(".answers tbody tr").Count);
        Assert.True(Progress.Sessions.Single().IsComplete);

        cut.Find("#next-level").Click();
        Assert.Equal(2, Training.ActiveCorrection!.Level.Number);
        Assert.Contains("Question 1 of 5", cut.Markup, StringComparison.Ordinal);
    }

    [Fact]
    public void Without_a_listening_setup_no_session_starts()
    {
        var cut = Render<CorrectionExercise>();

        Assert.Contains("Set your listening level first", cut.Markup, StringComparison.Ordinal);
        Assert.Null(Training.Current);
    }

    [Fact]
    public void Opening_by_link_starts_the_given_level_on_pink_noise()
    {
        GivenListeningSetup();
        Services.GetRequiredService<NavigationManager>().NavigateTo("train/eq-correction?level=5");

        Render<CorrectionExercise>();

        Assert.Equal(5, Training.ActiveCorrection!.Level.Number);
        Assert.Null(Training.CorrectionTrack);
        Assert.Equal(2, Plot.InitialBands.Count);
    }

    [Fact]
    public async Task Keyboard_switches_what_is_heard_and_checks()
    {
        await GivenSessionAsync(1);
        var cut = Render<CorrectionExercise>();
        var shortcuts = cut.FindComponent<Components.KeyboardShortcuts>().Instance;

        await cut.InvokeAsync(() => shortcuts.OnShortcut("1"));
        Assert.Equal("monitor:A", Engine.Calls[^1]);
        await cut.InvokeAsync(() => shortcuts.OnShortcut("Enter"));

        Assert.NotNull(cut.Find("#verdict-title"));
    }

    [Fact]
    public async Task The_band_exercise_page_does_not_take_eq_correction()
    {
        await GivenSessionAsync(1);

        var cut = Render<Exercise>(p => p.Add(e => e.Slug, "eq-correction"));

        Assert.Contains("There is no such exercise", cut.Markup, StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_slow_track_url_does_not_break_the_first_render()
    {
        var song = FakeTrackLibrary.Track("Song");
        Tracks.Tracks.Add(song);
        var session = await GivenSessionAsync(3, song);
        Tracks.UrlGate = new TaskCompletionSource();

        var cut = Render<CorrectionExercise>();
        Assert.Equal(session.Current.Start, Plot.InitialBands);
        Assert.NotNull(cut.Find("#correction-q"));

        Tracks.UrlGate.SetResult();
        cut.WaitForAssertion(() => Assert.Contains($"source:Clip:{FakeTrackLibrary.UrlOf(song.Id)}:-6", Engine.Calls));
    }
}
