using Bunit;
using Headroom.Core.Audio;
using Headroom.Core.Listening;
using Headroom.Core.Training;
using Headroom.Web.Audio;
using Headroom.Web.Components;
using Headroom.Web.Pages;
using Headroom.Web.Training;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;

namespace Headroom.Web.Tests;

public class ExerciseTests : WebTestContext
{
    private TrainingService Training => Services.GetRequiredService<TrainingService>();

    private IRenderedComponent<Exercise> RenderExercise(string slug = "eq-band") =>
        Render<Exercise>(p => p.Add(e => e.Slug, slug));

    private async Task<TrainingSession> GivenSessionAsync(ExerciseKind kind, int level, uint seed = 1)
    {
        GivenListeningSetup();
        return await Training.StartAsync(ExerciseCatalog.Level(kind, level), seed);
    }

    private static void PickRightAnswer(IRenderedComponent<Exercise> cut, TrainingSession session)
    {
        cut.FindAll(".key")[session.Current.BandIndex].Click();
        if (session.Level.WithCuts)
        {
            cut.Find(session.Current.Direction == GainDirection.Cut ? "#dir-cut" : "#dir-boost").Click();
        }
    }

    [Fact]
    public async Task An_eq_question_plays_the_bell_on_path_b_level_matched_with_the_spectrum_hidden()
    {
        var session = await GivenSessionAsync(ExerciseKind.EqBandId, 3);
        var cut = RenderExercise();

        var question = session.Current;
        Assert.Equal(question.Chain, Engine.Chain);
        Assert.Equal(["source:PinkNoise", "chain:1", $"match:{Math.Round(LoudnessMatch.PinkNoiseGainDb(question.Chain), 2).ToString(System.Globalization.CultureInfo.InvariantCulture)}", "monitor:B"], Engine.Calls.TakeLast(4));
        Assert.True(question.GainDb > 0 ? Engine.LevelMatchDb < 0 : Engine.LevelMatchDb > 0);
        Assert.Empty(Engine.Plots);
        Assert.Contains("Question 1 of 10", cut.Markup, StringComparison.Ordinal);
        Assert.Equal(10, cut.FindAll(".key").Count);
    }

    [Fact]
    public async Task A_frequency_question_plays_a_dry_sine()
    {
        var session = await GivenSessionAsync(ExerciseKind.FrequencyRecognition, 2);
        var cut = RenderExercise("frequency");

        Assert.Contains($"source:Sine:{session.Current.FrequencyHz}", Engine.Calls);
        Assert.Equal(["chain:0", "match:0", "monitor:A"], Engine.Calls.TakeLast(3));
        Assert.Empty(cut.FindAll("#monitor-a"));
        Assert.Equal(7, cut.FindAll(".key").Count);
    }

    [Fact]
    public async Task Check_stays_disabled_until_band_and_direction_are_picked()
    {
        await GivenSessionAsync(ExerciseKind.EqBandId, 3);
        var cut = RenderExercise();

        Assert.True(cut.Find("#check").HasAttribute("disabled"));
        cut.FindAll(".key")[4].Click();
        Assert.True(cut.Find("#check").HasAttribute("disabled"));
        Assert.Contains("Pick a band and direction", cut.Find("#check").TextContent, StringComparison.Ordinal);
        cut.Find("#dir-cut").Click();

        Assert.False(cut.Find("#check").HasAttribute("disabled"));
    }

    [Fact]
    public async Task A_right_answer_reveals_the_result_with_spectra_curve_and_a_marker_and_is_stored()
    {
        var session = await GivenSessionAsync(ExerciseKind.EqBandId, 3);
        var cut = RenderExercise();
        var question = session.Current;

        PickRightAnswer(cut, session);
        cut.Find("#check").Click();

        Assert.Contains("Correct", cut.Find("#verdict-title").TextContent, StringComparison.Ordinal);
        var plot = Engine.Plot;
        Assert.Equal((true, true, true, false), (plot.Options.ShowA, plot.Options.ShowB, plot.Options.ShowCurve, plot.Options.Editable));
        var marker = Assert.Single(plot.Options.Markers!);
        Assert.Equal((question.FrequencyHz, MarkerTone.Good), (marker.FrequencyHz, marker.Tone));

        var result = Assert.Single(Progress.Results);
        Assert.Equal((question.FrequencyHz, question.FrequencyHz, 12, 12), (result.FrequencyHz, result.AnswerHz, result.Points, result.MaxPoints));
        var stored = Assert.Single(Progress.Sessions);
        Assert.Equal((1, 12, 12, false), (stored.Answered, stored.Points, stored.MaxPoints, stored.IsComplete));
        Assert.Equal(stored.Id, result.SessionId);
    }

    [Fact]
    public async Task A_wrong_answer_marks_both_the_answer_and_what_was_picked()
    {
        var session = await GivenSessionAsync(ExerciseKind.FrequencyRecognition, 3);
        var cut = RenderExercise("frequency");
        var truth = session.Current.BandIndex;
        var wrong = truth < 5 ? truth + 3 : truth - 3;

        cut.FindAll(".key")[wrong].Click();
        cut.Find("#check").Click();

        Assert.StartsWith("Not quite: three octaves too", cut.Find("#verdict-title").TextContent, StringComparison.Ordinal);
        var markers = Engine.Plot.Options.Markers!;
        Assert.Equal([MarkerTone.Good, MarkerTone.Bad], markers.Select(m => m.Tone));
        Assert.True(markers[1].Dashed);
        Assert.False(Engine.Plot.Options.ShowCurve);
        Assert.Equal(0, Assert.Single(Progress.Results).Points);
    }

    [Fact]
    public async Task Next_question_hides_the_result_and_sets_up_the_new_question()
    {
        var session = await GivenSessionAsync(ExerciseKind.EqBandId, 2);
        var cut = RenderExercise();
        PickRightAnswer(cut, session);
        cut.Find("#check").Click();
        var plot = Engine.Plot;

        cut.Find("#next").Click();

        Assert.True(plot.Disposed);
        Assert.Contains("Question 2 of 10", cut.Markup, StringComparison.Ordinal);
        Assert.Equal(session.Questions[1].Chain, Engine.Chain);
        Assert.Contains("✓", cut.Find(".progress li").TextContent, StringComparison.Ordinal);
        Assert.Empty(cut.FindAll(".key[aria-pressed=true]"));
    }

    [Fact]
    public async Task After_the_last_question_the_summary_shows_the_total_and_the_session_is_complete()
    {
        var session = await GivenSessionAsync(ExerciseKind.FrequencyRecognition, 1);
        var cut = RenderExercise("frequency");
        cut.Find("#exercise-play").Click();

        for (var i = 0; i < session.Questions.Count; i++)
        {
            PickRightAnswer(cut, session);
            cut.Find("#check").Click();
            cut.Find("#next").Click();
        }

        Assert.Contains("Session complete", cut.Markup, StringComparison.Ordinal);
        Assert.Contains("100 %", cut.Find("#summary-title").TextContent, StringComparison.Ordinal);
        Assert.Equal(10, cut.FindAll(".answers tbody tr").Count);
        Assert.Equal("stop", Engine.Calls[^1]);
        Assert.True(Assert.Single(Progress.Sessions).IsComplete);
        Assert.Equal(10, Progress.Results.Count);

        cut.Find("#next-level").Click();
        Assert.Equal(2, Training.Active!.Level.Number);
        Assert.Contains("Question 1 of 10", cut.Markup, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Keyboard_shortcuts_pick_band_direction_and_check()
    {
        var session = await GivenSessionAsync(ExerciseKind.EqBandId, 3);
        var cut = RenderExercise();
        var shortcuts = cut.FindComponent<KeyboardShortcuts>().Instance;
        var digit = session.Current.BandIndex == 9 ? "0" : (session.Current.BandIndex + 1).ToString(System.Globalization.CultureInfo.InvariantCulture);

        await cut.InvokeAsync(() => shortcuts.OnShortcut(digit));
        await cut.InvokeAsync(() => shortcuts.OnShortcut(session.Current.Direction == GainDirection.Cut ? "ArrowDown" : "ArrowUp"));
        await cut.InvokeAsync(() => shortcuts.OnShortcut("s"));
        Assert.Equal("monitor:A", Engine.Calls[^1]);
        await cut.InvokeAsync(() => shortcuts.OnShortcut("Enter"));

        Assert.Contains("Correct", cut.Find("#verdict-title").TextContent, StringComparison.Ordinal);
        await cut.InvokeAsync(() => shortcuts.OnShortcut("Enter"));
        Assert.Contains("Question 2 of 10", cut.Markup, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Open_in_explore_links_to_the_exact_eq_and_the_session_resumes_on_return()
    {
        var session = await GivenSessionAsync(ExerciseKind.EqBandId, 2);
        var cut = RenderExercise();
        PickRightAnswer(cut, session);
        cut.Find("#check").Click();
        var q = session.Current;

        Assert.Equal($"explore/eq?f={q.FrequencyHz}&g={q.GainDb}&q=1.41&back=eq-band", cut.Find("#open-in-explore").GetAttribute("href"));

        cut.Dispose();
        var again = RenderExercise();
        Assert.NotNull(again.Find("#verdict-title"));
        Assert.Same(session, Training.Active);
    }

    [Fact]
    public async Task Small_speakers_get_no_bands_they_cannot_play()
    {
        GivenListeningSetup(PlaybackDevice.LaptopSpeakers);
        await Training.StartAsync(ExerciseCatalog.Level(ExerciseKind.EqBandId, 2));
        var cut = RenderExercise();

        Assert.Equal(8, cut.FindAll(".key").Count);
        Assert.Equal("125", cut.FindAll(".key .mono")[0].TextContent.Trim());
    }

    [Fact]
    public async Task Training_goes_on_when_the_browser_refuses_storage()
    {
        Progress.Unavailable = true;
        var session = await GivenSessionAsync(ExerciseKind.EqBandId, 1);
        var cut = RenderExercise();
        PickRightAnswer(cut, session);
        cut.Find("#check").Click();

        Assert.Contains("can't be saved", cut.Find("[role=alert]").TextContent, StringComparison.Ordinal);
        Assert.Contains("Correct", cut.Find("#verdict-title").TextContent, StringComparison.Ordinal);
    }

    [Fact]
    public void Opening_an_exercise_by_link_starts_a_session_at_the_given_level()
    {
        GivenListeningSetup();
        Services.GetRequiredService<NavigationManager>().NavigateTo("train/eq-band?level=4");

        var cut = RenderExercise();

        Assert.Equal(4, Training.Active!.Level.Number);
        Assert.Contains("±6 dB", cut.Markup, StringComparison.Ordinal);
    }

    [Fact]
    public void An_unknown_exercise_says_so()
    {
        var cut = RenderExercise("nope");

        Assert.Contains("There is no such exercise", cut.Markup, StringComparison.Ordinal);
        Assert.Null(Training.Active);
    }

    [Fact]
    public async Task End_session_forgets_it_and_goes_back_to_train()
    {
        await GivenSessionAsync(ExerciseKind.EqBandId, 1);
        var cut = RenderExercise();

        cut.Find("#end-session").Click();

        Assert.Null(Training.Active);
        Assert.EndsWith("/train", Services.GetRequiredService<NavigationManager>().Uri, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Next_waits_until_the_answer_is_saved()
    {
        var session = await GivenSessionAsync(ExerciseKind.EqBandId, 2);
        var cut = RenderExercise();
        var first = session.Current;
        Progress.SaveGate = new TaskCompletionSource();

        PickRightAnswer(cut, session);
        cut.Find("#check").Click();
        Assert.True(cut.Find("#next").HasAttribute("disabled"));
        await cut.InvokeAsync(() => cut.FindComponent<KeyboardShortcuts>().Instance.OnShortcut("Enter"));
        Assert.Equal(0, session.CurrentIndex);

        Progress.SaveGate.SetResult();
        cut.WaitForState(() => !cut.Find("#next").HasAttribute("disabled"));
        Assert.Equal(first.FrequencyHz, Engine.Plot.Options.Markers![0].FrequencyHz);
        Assert.Equal(first.FrequencyHz, Assert.Single(Progress.Results).FrequencyHz);
        cut.Find("#next").Click();
        cut.WaitForAssertion(() => Assert.Contains("Question 2 of 10", cut.Markup, StringComparison.Ordinal));
    }

    [Fact]
    public void Without_a_listening_setup_no_session_starts()
    {
        var cut = RenderExercise();

        Assert.Contains("Set your listening level first", cut.Markup, StringComparison.Ordinal);
        Assert.Null(Training.Active);
        Assert.Empty(Progress.Sessions);
    }

    [Fact]
    public async Task A_device_change_before_the_first_answer_draws_new_questions()
    {
        var old = await GivenSessionAsync(ExerciseKind.EqBandId, 2);
        await Services.GetRequiredService<Headroom.Web.Listening.ListeningSetupService>().SaveAsync(PlaybackDevice.PhoneSpeakers, -9);

        var cut = RenderExercise();

        Assert.NotSame(old, Training.Active);
        Assert.Equal((2, PlaybackDevice.PhoneSpeakers), (Training.Active!.Level.Number, Training.ActiveRecord!.Device));
        Assert.Equal("250", cut.FindAll(".key .mono")[0].TextContent.Trim());
    }

    [Fact]
    public async Task A_device_change_mid_session_keeps_the_session()
    {
        var session = await GivenSessionAsync(ExerciseKind.EqBandId, 2);
        await Training.AnswerAsync(new Answer(session.Current.BandIndex));
        await Services.GetRequiredService<Headroom.Web.Listening.ListeningSetupService>().SaveAsync(PlaybackDevice.PhoneSpeakers, -9);

        RenderExercise();

        Assert.Same(session, Training.Active);
    }
}
