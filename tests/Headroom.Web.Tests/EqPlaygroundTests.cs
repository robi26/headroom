using Bunit;
using Headroom.Core.Audio;
using Headroom.Core.Eq;
using Headroom.Core.Experiments;
using Headroom.Web.Experiments;
using Headroom.Web.Pages;
using Headroom.Web.Tests.Fakes;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;

namespace Headroom.Web.Tests;

public class EqPlaygroundTests : WebTestContext
{
    [Fact]
    public void Without_a_listening_setup_the_page_asks_for_it_and_keeps_sound_off()
    {
        var cut = Render<EqPlayground>();

        Assert.Contains("Set your listening level first", cut.Markup, StringComparison.Ordinal);
        Assert.True(cut.Find("#eq-play").HasAttribute("disabled"));
    }

    [Fact]
    public void With_a_listening_setup_play_starts_at_the_saved_level()
    {
        GivenListeningSetup(levelDb: -9);
        var cut = Render<EqPlayground>();

        Assert.Equal("output:-9", Engine.Calls[0]);
        cut.Find("#eq-play").Click();

        Assert.Equal(["start", "play"], Engine.Calls.TakeLast(2));
        Assert.DoesNotContain("Set your listening level first", cut.Markup, StringComparison.Ordinal);
    }

    [Fact]
    public void Starts_with_the_default_bands_on_an_editable_plot()
    {
        var cut = Render<EqPlayground>();

        Assert.True(Engine.Plot.Options.Editable);
        Assert.Equal(EqBands.Default, Engine.Plot.InitialBands);
        Assert.Equal(4, cut.FindAll(".band:not(.add)").Count);
    }

    [Fact]
    public void Adding_bands_stops_at_five()
    {
        var cut = Render<EqPlayground>();

        cut.Find(".band.add").Click();

        Assert.Equal(5, Engine.Plot.SetBandsCalls[^1].Bands.Count);
        Assert.Empty(cut.FindAll(".band.add"));
        Assert.Contains("5 of 5", cut.Markup, StringComparison.Ordinal);
    }

    [Fact]
    public void Removing_bands_stops_at_one()
    {
        var cut = Render<EqPlayground>();
        var remove = () => cut.FindAll("button").Single(b => b.TextContent.Trim() == "Remove band");

        for (var i = 0; i < 3; i++)
        {
            remove().Click();
        }

        Assert.Single(Engine.Plot.SetBandsCalls[^1].Bands);
        Assert.True(remove().HasAttribute("disabled"));
    }

    [Fact]
    public void Moving_the_gain_slider_pushes_the_bands_to_the_plot()
    {
        var cut = Render<EqPlayground>();
        cut.FindAll(".band")[1].Click();

        cut.Find("#eq-gain").Input("6");

        var (bands, selected) = Engine.Plot.SetBandsCalls[^1];
        Assert.Equal(1, selected);
        Assert.Equal(6, bands[1].GainDb);
        Assert.Contains("+6.0 dB", cut.Markup, StringComparison.Ordinal);
    }

    [Fact]
    public void Switching_a_band_to_a_shelf_hides_Q()
    {
        var cut = Render<EqPlayground>();
        cut.FindAll(".band")[1].Click();

        cut.FindAll("[aria-label='Filter type'] button")[2].Click();

        Assert.Equal(FilterKind.HighShelf, Engine.Plot.SetBandsCalls[^1].Bands[1].Kind);
        Assert.Empty(cut.FindAll("#eq-q"));
    }

    [Fact]
    public async Task Dragging_on_the_plot_updates_the_readouts_without_pushing_the_bands_back()
    {
        var cut = Render<EqPlayground>();
        var plot = Engine.Plot;
        var pushesBefore = plot.SetBandsCalls.Count;

        await cut.InvokeAsync(() => plot.Listener!.OnBandChangedAsync(2, new ProcessorSpec(FilterKind.Peaking, 3150, 4.5, 2), final: false));

        Assert.Equal(pushesBefore, plot.SetBandsCalls.Count);
        Assert.Contains("3.15 kHz", cut.FindAll(".band")[2].TextContent, StringComparison.Ordinal);
        Assert.Equal("Band 3", cut.Find("#band-title").TextContent);
    }

    [Fact]
    public void A_guided_experiment_starts_with_its_first_preset_and_applies_the_next_ones()
    {
        Services.GetRequiredService<NavigationManager>().NavigateTo("explore/eq?experiment=what-q-does");
        var cut = Render<EqPlayground>();

        Assert.Equal(4.32, Assert.Single(Engine.Plot.InitialBands).Q);
        Assert.Contains("monitor:B", Engine.Calls);
        Assert.Contains("step 1 of 4", cut.Markup, StringComparison.Ordinal);

        cut.FindAll("button").Single(b => b.TextContent.Trim() == "Next step").Click();

        Assert.Equal(1.41, Assert.Single(Engine.Plot.SetBandsCalls[^1].Bands).Q);
        Assert.Contains("step 2 of 4", cut.Markup, StringComparison.Ordinal);
    }

    [Fact]
    public async Task The_plot_waits_for_a_slowly_loading_experiment_before_it_attaches()
    {
        // In the browser the experiment list arrives over HTTP, after the first render.
        var slow = new SlowCatalog();
        Services.AddSingleton<IExperimentCatalog>(slow);
        Services.GetRequiredService<NavigationManager>().NavigateTo("explore/eq?experiment=what-q-does");

        var cut = Render<EqPlayground>();
        Assert.Empty(Engine.Plots);

        await cut.InvokeAsync(slow.Release);

        Assert.Equal(4.32, Assert.Single(Engine.Plot.InitialBands).Q);
    }

    private sealed class SlowCatalog : IExperimentCatalog
    {
        private readonly TaskCompletionSource<IReadOnlyList<Experiment>> _all = new();

        public Task<IReadOnlyList<Experiment>> GetAllAsync() => _all.Task;

        public async Task Release() => _all.SetResult(await new FileExperimentCatalog().GetAllAsync());
    }
}
