using Bunit;
using Headroom.Web.Pages;
using Headroom.Web.Storage;
using Headroom.Web.Tests.Fakes;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;

namespace Headroom.Web.Tests;

public class EqPlaygroundTrackTests : WebTestContext
{
    public EqPlaygroundTrackTests() => GivenListeningSetup();

    private static void ChooseYourTrack(IRenderedComponent<EqPlayground> cut) =>
        cut.FindAll("[aria-label=Source] button").Single(b => b.TextContent.Trim() == "Your track").Click();

    [Fact]
    public void Your_track_without_tracks_invites_a_file_and_keeps_play_off()
    {
        var cut = Render<EqPlayground>();

        ChooseYourTrack(cut);

        Assert.Contains("Add a music file", cut.Markup, StringComparison.Ordinal);
        Assert.Contains("nothing is uploaded", cut.Markup, StringComparison.Ordinal);
        Assert.True(cut.Find("#eq-play").HasAttribute("disabled"));
        Assert.Equal("source:PinkNoise", Engine.Calls[^1]);
    }

    [Fact]
    public void Choosing_your_track_plays_the_newest_one_at_its_level_correction()
    {
        var song = FakeTrackLibrary.Track("Song", gainDb: -7.5);
        Tracks.Tracks.Add(song);
        var cut = Render<EqPlayground>();

        ChooseYourTrack(cut);

        Assert.Equal($"source:Clip:{FakeTrackLibrary.UrlOf(song.Id)}:-7.5", Engine.Calls[^1]);
        Assert.False(cut.Find("#eq-play").HasAttribute("disabled"));
        Assert.Equal("true", cut.Find(".track").GetAttribute("aria-pressed"));
        Assert.Contains("3:05", cut.Find(".track").TextContent, StringComparison.Ordinal);
    }

    [Fact]
    public void An_imported_file_is_listed_selected_and_played()
    {
        var cut = Render<EqPlayground>();
        ChooseYourTrack(cut);
        var song = FakeTrackLibrary.Track("New song");
        Tracks.NextImport = () => song;

        cut.Find("#track-file").Change("");

        Assert.Equal($"source:Clip:{FakeTrackLibrary.UrlOf(song.Id)}:-6", Engine.Calls[^1]);
        Assert.Contains("New song", cut.Find(".track[aria-pressed=true]").TextContent, StringComparison.Ordinal);
    }

    [Fact]
    public void A_file_that_cannot_be_used_says_why()
    {
        var cut = Render<EqPlayground>();
        ChooseYourTrack(cut);
        Tracks.NextImport = () => throw new TrackImportException("This browser can't play \"x.xyz\".");

        cut.Find("#track-file").Change("");

        Assert.Contains("can't play", cut.Find("[role=alert]").TextContent, StringComparison.Ordinal);
        Assert.Empty(cut.FindAll(".track"));
    }

    [Fact]
    public void Removing_the_playing_track_moves_to_the_next_and_stops_when_none_is_left()
    {
        var first = FakeTrackLibrary.Track("First");
        var second = FakeTrackLibrary.Track("Second");
        Tracks.Tracks.AddRange([first, second]);
        var cut = Render<EqPlayground>();
        ChooseYourTrack(cut);
        cut.Find("#eq-play").Click();

        cut.FindAll(".remove")[0].Click();
        Assert.Equal($"source:Clip:{FakeTrackLibrary.UrlOf(second.Id)}:-6", Engine.Calls[^1]);

        cut.Find(".remove").Click();
        Assert.Equal(["stop", "source:PinkNoise"], Engine.Calls.TakeLast(2));
        Assert.True(cut.Find("#eq-play").HasAttribute("disabled"));
        Assert.Empty(Tracks.Tracks);
    }

    [Fact]
    public void The_chosen_track_is_remembered_for_the_next_visit()
    {
        var first = FakeTrackLibrary.Track("First");
        var second = FakeTrackLibrary.Track("Second");
        Tracks.Tracks.AddRange([first, second]);
        var cut = Render<EqPlayground>();
        ChooseYourTrack(cut);
        cut.FindAll(".track")[1].Click();
        cut.Dispose();
        Engine.Calls.Clear();

        var again = Render<EqPlayground>();

        Assert.Contains($"source:Clip:{FakeTrackLibrary.UrlOf(second.Id)}:-6", Engine.Calls);
        Assert.Contains("Second", again.Find(".track[aria-pressed=true]").TextContent, StringComparison.Ordinal);
    }

    [Fact]
    public void An_experiment_or_an_exercise_result_starts_on_pink_noise_even_with_a_saved_track()
    {
        Tracks.Tracks.Add(FakeTrackLibrary.Track("Song"));
        var cut = Render<EqPlayground>();
        ChooseYourTrack(cut);
        cut.Dispose();
        Engine.Calls.Clear();

        Services.GetRequiredService<NavigationManager>().NavigateTo("explore/eq?f=1000&g=6");
        Render<EqPlayground>();

        Assert.Contains("source:PinkNoise", Engine.Calls);
        Assert.DoesNotContain(Engine.Calls, c => c.StartsWith("source:Clip", StringComparison.Ordinal));
    }
}
