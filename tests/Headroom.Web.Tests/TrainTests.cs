using Bunit;
using Headroom.Core.Training;
using Headroom.Web.Pages;
using Headroom.Web.Training;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;

namespace Headroom.Web.Tests;

public class TrainTests : WebTestContext
{
    private TrainingService Training => Services.GetRequiredService<TrainingService>();

    [Fact]
    public void Lists_both_exercises_with_their_levels()
    {
        GivenListeningSetup();
        var cut = Render<Train>();

        Assert.Contains("Frequency recognition", cut.Markup, StringComparison.Ordinal);
        Assert.Contains("EQ boost/cut ID", cut.Markup, StringComparison.Ordinal);
        Assert.Equal(
            ExerciseCatalog.FrequencyLevels.Count + ExerciseCatalog.EqLevels.Count + CorrectionCatalog.Levels.Count + RingOutCatalog.Levels.Count + HighPassCatalog.Levels.Count,
            cut.FindAll(".level").Count);
        Assert.Contains("At the console", cut.Markup, StringComparison.Ordinal);
        Assert.Contains("Ring out", cut.Markup, StringComparison.Ordinal);
        Assert.Contains("EQ correction", cut.Markup, StringComparison.Ordinal);
        Assert.DoesNotContain("Set your listening level first", cut.Markup, StringComparison.Ordinal);
    }

    [Fact]
    public void Start_begins_a_session_at_the_chosen_level()
    {
        GivenListeningSetup();
        var cut = Render<Train>();

        cut.FindAll(".level").Single(b => b.TextContent.Contains("±6 dB", StringComparison.Ordinal)).Click();
        cut.Find("#start-eq-band").Click();

        Assert.Equal((ExerciseKind.EqBandId, 4), (Training.Active!.Level.Kind, Training.Active.Level.Number));
        Assert.EndsWith("/train/eq-band", Services.GetRequiredService<NavigationManager>().Uri, StringComparison.Ordinal);
        Assert.Single(Progress.Sessions);
    }

    [Fact]
    public async Task A_session_in_progress_can_be_continued_or_discarded()
    {
        GivenListeningSetup();
        await Training.StartAsync(ExerciseCatalog.Level(ExerciseKind.FrequencyRecognition, 2));
        var cut = Render<Train>();

        Assert.Equal("train/frequency", cut.Find("#resume").GetAttribute("href"));
        cut.FindAll("button").Single(b => b.TextContent.Trim() == "Discard").Click();

        Assert.Null(Training.Active);
        Assert.Empty(cut.FindAll("#resume"));
    }

    [Fact]
    public async Task Recent_sessions_are_listed_and_preselect_the_last_level()
    {
        GivenListeningSetup();
        var session = await Training.StartAsync(ExerciseCatalog.Level(ExerciseKind.EqBandId, 3));
        await Training.AnswerAsync(new Answer(session.Current.BandIndex, session.Current.Direction));
        Training.End();

        var cut = Render<Train>();

        var row = Assert.Single(cut.FindAll(".recent tbody tr"));
        Assert.Contains("1 / 10", row.TextContent, StringComparison.Ordinal);
        Assert.Contains("100 %", row.TextContent, StringComparison.Ordinal);
        Assert.Contains("Start level 3", cut.Find("#start-eq-band").TextContent, StringComparison.Ordinal);
    }

    [Fact]
    public void Exercises_start_only_after_the_listening_setup()
    {
        var cut = Render<Train>();

        Assert.True(cut.Find("#start-eq-band").HasAttribute("disabled"));
        Assert.Contains("Set your listening level first", cut.Markup, StringComparison.Ordinal);
    }

    [Fact]
    public void Eq_correction_starts_on_the_chosen_track_and_level()
    {
        GivenListeningSetup();
        var song = Fakes.FakeTrackLibrary.Track("Song");
        Tracks.Tracks.Add(song);
        var cut = Render<Train>();

        cut.FindAll(".level").Single(b => b.TextContent.Contains("2 bells", StringComparison.Ordinal)).Click();
        cut.Find("#eq-correction-source").Change(song.Id.ToString());
        cut.Find("#start-eq-correction").Click();

        Assert.Equal(4, Training.ActiveCorrection!.Level.Number);
        Assert.Same(song, Training.Track);
        Assert.Equal((125.0, 8000.0), (Training.ActiveCorrection.LowHz, Training.ActiveCorrection.HighHz));
        Assert.Equal(song.Id, Assert.Single(Progress.Sessions).TrackId);
        Assert.EndsWith("/train/eq-correction", Services.GetRequiredService<NavigationManager>().Uri, StringComparison.Ordinal);
    }

    [Fact]
    public async Task An_eq_correction_session_in_progress_can_be_continued()
    {
        GivenListeningSetup();
        await Training.StartCorrectionAsync(CorrectionCatalog.Level(2), track: null);

        var cut = Render<Train>();

        Assert.Equal("train/eq-correction", cut.Find("#resume").GetAttribute("href"));
        Assert.Contains("EQ correction · level 2 · 0 of 5", cut.Find(".resume").TextContent, StringComparison.Ordinal);
    }

    [Fact]
    public void Ring_out_and_high_pass_start_from_their_cards()
    {
        GivenListeningSetup();
        var cut = Render<Train>();

        cut.Find("#start-ring-out").Click();
        Assert.NotNull(Training.ActiveRingOut);
        Assert.EndsWith("/train/ring-out", Services.GetRequiredService<NavigationManager>().Uri, StringComparison.Ordinal);

        cut.Find("#start-high-pass").Click();
        Assert.NotNull(Training.ActiveHighPass);
        Assert.Null(Training.ActiveRingOut);
        Assert.EndsWith("/train/high-pass", Services.GetRequiredService<NavigationManager>().Uri, StringComparison.Ordinal);
    }

    [Fact]
    public async Task The_cards_wait_for_the_last_session_so_they_start_on_its_level_and_track()
    {
        GivenListeningSetup();
        var song = Fakes.FakeTrackLibrary.Track("Song");
        Tracks.Tracks.Add(song);
        await Training.StartRingOutAsync(RingOutCatalog.Level(3), song);
        Training.End();
        Tracks.ListGate = new TaskCompletionSource();

        var cut = Render<Train>();
        Assert.Contains("Loading your sessions", cut.Markup, StringComparison.Ordinal);
        Tracks.ListGate.SetResult();

        cut.WaitForAssertion(() => Assert.Contains("Start level 3", cut.Find("#start-ring-out").TextContent, StringComparison.Ordinal));
        Assert.Equal(song.Id.ToString(), cut.Find("#ring-out-source").GetAttribute("value"));
    }
}
