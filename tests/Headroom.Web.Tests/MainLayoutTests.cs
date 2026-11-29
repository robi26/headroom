using Bunit;
using Headroom.Core.Listening;
using Headroom.Web.Layout;
using Headroom.Web.Listening;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;

namespace Headroom.Web.Tests;

public class MainLayoutTests : WebTestContext
{
    [Fact]
    public async Task The_top_bar_shows_the_listening_setup_and_follows_changes()
    {
        var cut = Render<MainLayout>(p => p.Add(l => l.Body, (RenderFragment)(_ => { })));
        Assert.Contains("Set listening level", cut.Find(".listening").TextContent, StringComparison.Ordinal);

        await cut.InvokeAsync(() => Services.GetRequiredService<ListeningSetupService>().SaveAsync(PlaybackDevice.LaptopSpeakers, -6));

        Assert.Contains("Laptop speakers · level set", cut.Find(".listening").TextContent, StringComparison.Ordinal);
    }
}
