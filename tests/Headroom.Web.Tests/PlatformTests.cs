using Bunit;
using Headroom.Core.Training;
using Headroom.Web.Components;
using Headroom.Web.Layout;
using Headroom.Web.Platform;
using Headroom.Web.Training;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;

namespace Headroom.Web.Tests;

/// <summary>The installed app (M4): updates, installing and keeping the data.</summary>
public class PlatformTests : WebTestContext
{
    [Fact]
    public async Task A_new_version_waits_until_the_user_reloads()
    {
        var cut = RenderLayout();
        Assert.Empty(cut.FindAll(".update-ready"));

        await cut.InvokeAsync(Platform.OfferUpdate);

        Assert.Equal("A new version of Headroom is ready.", cut.Find(".update-ready p").TextContent);
        Assert.Equal(0, Platform.UpdatesApplied);
        cut.Find("#update-reload").Click();
        Assert.Equal(1, Platform.UpdatesApplied);
    }

    [Fact]
    public async Task During_a_session_the_update_notice_says_what_a_reload_ends()
    {
        GivenListeningSetup();
        await Services.GetRequiredService<TrainingService>().StartRingOutAsync(RingOutCatalog.Level(1), track: null);
        var cut = RenderLayout();

        await cut.InvokeAsync(Platform.OfferUpdate);

        Assert.Contains("Reloading ends your «Ring out» session; the answers so far are saved.", cut.Find(".update-ready").TextContent, StringComparison.Ordinal);
    }

    [Fact]
    public async Task The_install_card_appears_when_the_browser_offers_installing()
    {
        var cut = Render<InstallCard>();
        Assert.Empty(cut.FindAll("#install"));

        await cut.InvokeAsync(Platform.OfferInstall);
        cut.Find("#install").Click();

        Assert.Empty(cut.FindAll("#install"));
        Assert.Contains("Headroom is installed", cut.Markup, StringComparison.Ordinal);
    }

    [Fact]
    public void Data_the_browser_may_clear_can_be_kept()
    {
        var cut = Render<StorageCard>();

        Assert.Contains("may delete your progress and tracks", cut.Find("#storage").TextContent, StringComparison.Ordinal);
        Assert.Contains("They use 3.4 MB.", cut.Find("#storage").TextContent, StringComparison.Ordinal);
        cut.Find("#persist").Click();

        Assert.Equal(1, Platform.PersistRequests);
        Assert.Contains("This browser keeps your progress and tracks.", cut.Find("#storage").TextContent, StringComparison.Ordinal);
        Assert.Empty(cut.FindAll("#persist"));
    }

    [Fact]
    public void A_refusal_is_explained()
    {
        Platform.GrantPersistence = false;
        var cut = Render<StorageCard>();

        cut.Find("#persist").Click();

        Assert.Contains("The browser did not agree.", cut.Find("[role=status]").TextContent, StringComparison.Ordinal);
        Assert.NotEmpty(cut.FindAll("#persist"));
    }

    [Fact]
    public void Without_a_storage_API_there_is_nothing_to_show()
    {
        Platform.Storage = new StorageStatus(false, false, 0, 0);

        Assert.Empty(Render<StorageCard>().FindAll("#storage"));
    }

    private IRenderedComponent<MainLayout> RenderLayout() =>
        Render<MainLayout>(p => p.Add(l => l.Body, (RenderFragment)(_ => { })));
}
