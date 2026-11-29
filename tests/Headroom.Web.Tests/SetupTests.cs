using Bunit;
using Headroom.Core.Listening;
using Headroom.Web.Listening;
using Headroom.Web.Pages;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;

namespace Headroom.Web.Tests;

public class SetupTests : WebTestContext
{
    [Fact]
    public void Plays_pink_noise_on_a_dry_path_at_the_chosen_level()
    {
        var cut = Render<Setup>();
        Engine.Calls.Clear();

        cut.Find("#setup-level").Input("-12");
        cut.Find("#setup-play").Click();

        Assert.Equal(["output:-12", "start", "play"], Engine.Calls);
    }

    [Fact]
    public void Saving_stores_device_and_level_and_returns_to_the_page_that_asked()
    {
        var navigation = Services.GetRequiredService<NavigationManager>();
        navigation.NavigateTo("setup?returnUrl=%2Fexplore%2Feq");
        var cut = Render<Setup>();

        cut.FindAll("input[type=radio]")[2].Change(true);
        cut.Find("#setup-level").Input("-15");
        cut.Find("#setup-save").Click();

        var setup = Services.GetRequiredService<ListeningSetupService>().Current;
        Assert.Equal(PlaybackDevice.LaptopSpeakers, setup?.Device);
        Assert.Equal(-15, setup?.OutputLevelDb);
        Assert.True(Store.Values.ContainsKey(ListeningSetup.StorageKey));
        Assert.EndsWith("/explore/eq", navigation.Uri, StringComparison.Ordinal);
    }

    [Fact]
    public void Shows_the_saved_setup_when_opened_again()
    {
        GivenListeningSetup(PlaybackDevice.StudioMonitors, -10.5);

        var cut = Render<Setup>();

        Assert.True(cut.FindAll("input[type=radio]")[1].HasAttribute("checked"));
        Assert.Contains("−10.5 dB", cut.Markup, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("/explore/eq", true)]
    [InlineData("/explore/eq?experiment=octaves", true)]
    [InlineData("//evil.example", false)]
    [InlineData("/\\evil.example", false)]
    [InlineData("https://evil.example", false)]
    [InlineData("/http:evil.example", false)]
    [InlineData("/javascript:alert(1)", false)]
    [InlineData("/explore/eq?note=a:b", true)]
    [InlineData("explore", false)]
    [InlineData(null, false)]
    public void Only_returns_to_paths_inside_the_app(string? url, bool allowed) =>
        Assert.Equal(allowed, Setup.IsLocalPath(url));
}
