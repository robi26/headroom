using Bunit;
using Headroom.Core.Audio;
using Headroom.Core.Training;
using Headroom.Web.Pages;
using Headroom.Web.Tests.Fakes;
using Headroom.Web.Training;
using Microsoft.Extensions.DependencyInjection;

namespace Headroom.Web.Tests;

public class HighPassTrainingTests : WebTestContext
{
    private TrainingService Training => Services.GetRequiredService<TrainingService>();

    private FakePlot Plot => Engine.Plots[^1];

    private async Task<HighPassSession> GivenSessionAsync(int level = 1)
    {
        GivenListeningSetup();
        return await Training.StartHighPassAsync(HighPassCatalog.Level(level), track: null, seed: 2);
    }

    [Fact]
    public async Task Your_hpf_starts_at_the_bottom_and_only_its_frequency_can_move()
    {
        var session = await GivenSessionAsync();
        Render<HighPassTraining>();

        Assert.Equal([HighPass.Of(FilterKind.HighPass24, 20)], Engine.Chain);
        Assert.Equal("monitor:B", Engine.Calls[^1]);
        Assert.Equal((true, true, true, null), (Plot.Options.Editable, Plot.Options.LockGain, Plot.Options.LockQ, Plot.Options.Reference));
        Assert.Equal(session.Current.Start, Plot.InitialBands[0]);
    }

    [Fact]
    public async Task Reference_plays_the_hidden_hpf_and_original_plays_path_a()
    {
        var session = await GivenSessionAsync();
        var cut = Render<HighPassTraining>();

        cut.Find("#listen-reference").Click();
        Assert.Equal([session.Current.Hidden], Engine.Chain);

        cut.Find("#listen-original").Click();
        Assert.Equal("monitor:A", Engine.Calls[^1]);
    }

    [Fact]
    public async Task Moving_your_hpf_while_on_reference_switches_to_yours()
    {
        var session = await GivenSessionAsync();
        var cut = Render<HighPassTraining>();
        cut.Find("#listen-reference").Click();

        await cut.InvokeAsync(() => Plot.Listener!.OnBandChangedAsync(0, session.Current.Start with { FrequencyHz = 90 }, final: true));

        Assert.Equal("true", cut.Find("#listen-yours").GetAttribute("aria-pressed"));
        Assert.Contains("90 Hz", cut.Markup, StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_matched_corner_scores_full_points_and_the_reveal_draws_the_reference()
    {
        var session = await GivenSessionAsync();
        var cut = Render<HighPassTraining>();
        var hidden = session.Current.Hidden;
        await cut.InvokeAsync(() => Plot.Listener!.OnBandChangedAsync(0, hidden, final: true));

        cut.Find("#check").Click();

        Assert.Equal("Matched", cut.Find("#verdict-title").TextContent);
        Assert.Equal([hidden], Plot.Options.Reference);
        Assert.False(Plot.Options.Editable);
        var stored = Assert.Single(Progress.HighPassResults);
        Assert.Equal((10, hidden.FrequencyHz), (stored.Points, stored.Hidden.FrequencyHz));
    }

    [Fact]
    public async Task An_hpf_left_at_the_bottom_is_far_off()
    {
        await GivenSessionAsync();
        var cut = Render<HighPassTraining>();

        cut.Find("#check").Click();

        Assert.StartsWith("Not quite", cut.Find("#verdict-title").TextContent, StringComparison.Ordinal);
        Assert.Contains("too low", cut.Find("#verdict-title").TextContent, StringComparison.Ordinal);
    }

    [Fact]
    public async Task The_slider_sets_your_hpf()
    {
        await GivenSessionAsync();
        var cut = Render<HighPassTraining>();

        cut.Find("#hpf-freq").Input("300");

        Assert.Equal(FilterKind.HighPass24, Engine.Chain[0].Kind);
        Assert.InRange(Engine.Chain[0].FrequencyHz, 100, 200);
        Assert.Equal(Engine.Chain[0], Plot.SetBandsCalls[^1].Bands[0]);
    }

    [Fact]
    public async Task Level_2_uses_a_12_dB_slope()
    {
        await GivenSessionAsync(2);
        var cut = Render<HighPassTraining>();

        Assert.Equal(FilterKind.HighPass, Engine.Chain[0].Kind);
        Assert.Contains("12 dB/oct", cut.Markup, StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_slow_track_url_does_not_break_the_first_render()
    {
        var song = FakeTrackLibrary.Track("Song");
        Tracks.Tracks.Add(song);
        GivenListeningSetup();
        var session = await Training.StartHighPassAsync(HighPassCatalog.Level(2), song, seed: 2);
        Tracks.UrlGate = new TaskCompletionSource();

        Render<HighPassTraining>();

        Assert.Equal([session.Current.Start], Plot.InitialBands);
        Assert.Equal(FilterKind.HighPass, Plot.InitialBands[0].Kind);
        Tracks.UrlGate.SetResult();
    }
}
