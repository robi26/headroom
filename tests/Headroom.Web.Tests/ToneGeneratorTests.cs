using Bunit;
using Headroom.Web.Pages;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;

namespace Headroom.Web.Tests;

public class ToneGeneratorTests : WebTestContext
{
    [Fact]
    public void Opens_with_a_1_kHz_sine_on_a_dry_path()
    {
        var cut = Render<ToneGenerator>();

        Assert.Equal(["output:-6", "match:0", "chain:0", "monitor:A", "source:Sine:1000"], Engine.Calls);
        Assert.False(Engine.Plot.Options.Editable);
        Assert.Contains("B5 +21 ct", cut.Markup, StringComparison.Ordinal);
    }

    [Fact]
    public void Octave_buttons_double_and_halve_the_frequency()
    {
        var cut = Render<ToneGenerator>();

        cut.Find("#tone-octave-up").Click();
        Assert.Equal("tone:2000", Engine.Calls[^1]);
        Assert.Contains("2 kHz", cut.Find(".frequency").TextContent, StringComparison.Ordinal);

        cut.Find("#tone-octave-down").Click();
        cut.Find("#tone-octave-down").Click();
        Assert.Equal("tone:500", Engine.Calls[^1]);
    }

    [Fact]
    public void Typed_frequencies_are_kept_within_the_audible_range()
    {
        var cut = Render<ToneGenerator>();

        cut.Find("#tone-hz").Change("50000");

        Assert.Equal("tone:20000", Engine.Calls[^1]);
    }

    [Fact]
    public void A_tone_experiment_sets_its_frequencies()
    {
        Services.GetRequiredService<NavigationManager>().NavigateTo("explore/tone?experiment=octaves");
        var cut = Render<ToneGenerator>();

        Assert.Contains("source:Sine:220", Engine.Calls);
        cut.FindAll("button").Single(b => b.TextContent.Trim() == "Next step").Click();

        Assert.Equal("tone:440", Engine.Calls[^1]);
    }

    [Fact]
    public void Starts_at_the_frequency_from_an_exercise_result()
    {
        Services.GetRequiredService<NavigationManager>().NavigateTo("explore/tone?hz=4000&back=frequency");

        Render<ToneGenerator>();

        Assert.Contains("source:Sine:4000", Engine.Calls);
    }
}
