using Bunit;
using Headroom.Web.Pages;

namespace Headroom.Web.Tests;

public class PlaygroundTests : WebTestContext
{
    [Fact]
    public void Opening_the_page_configures_level_source_chain_and_monitor_without_starting()
    {
        Render<Playground>();

        Assert.Equal(["output:-6", "match:0", "source:PinkNoise", "chain:1", "monitor:A"], Engine.Calls);
    }

    [Fact]
    public void First_play_starts_the_engine_from_the_click()
    {
        var cut = Render<Playground>();
        Engine.Calls.Clear();

        cut.Find("#audio-play").Click();

        Assert.Equal(["start", "play", "status"], Engine.Calls);
        Assert.Contains("Limiter: brick-wall", cut.Find("[role=status]").TextContent, StringComparison.Ordinal);
    }

    [Fact]
    public void Switching_to_B_while_playing_crossfades_without_restarting()
    {
        var cut = Render<Playground>();
        cut.Find("#audio-play").Click();
        Engine.Calls.Clear();

        cut.FindAll("[aria-label=Monitor] button")[1].Click();

        Assert.Equal(["monitor:B"], Engine.Calls);
        Assert.Contains("path B", cut.Find("[role=status]").TextContent, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Leaving_the_page_while_playing_stops_playback()
    {
        var cut = Render<Playground>();
        cut.Find("#audio-play").Click();
        Engine.Calls.Clear();

        await DisposeComponentsAsync();

        Assert.Equal(["stop"], Engine.Calls);
    }

    [Fact]
    public async Task Leaving_the_page_while_stopped_sends_nothing()
    {
        Render<Playground>();
        Engine.Calls.Clear();

        await DisposeComponentsAsync();

        Assert.Empty(Engine.Calls);
    }

    [Fact]
    public async Task Leaving_the_page_while_Play_is_in_flight_still_stops_playback()
    {
        var cut = Render<Playground>();
        Engine.Calls.Clear();
        Engine.PlayGate = new TaskCompletionSource();

        var click = cut.Find("#audio-play").ClickAsync(new());
        var disposing = DisposeComponentsAsync();
        Assert.False(disposing.IsCompleted);

        Engine.PlayGate.SetResult();
        await click;
        await disposing;

        Assert.Equal(["start", "play", "stop"], Engine.Calls.Where(c => c != "status"));
    }

    [Fact]
    public async Task A_second_click_while_Play_is_still_running_stops_again()
    {
        var cut = Render<Playground>();
        Engine.Calls.Clear();
        Engine.PlayGate = new TaskCompletionSource();

        var first = cut.Find("#audio-play").ClickAsync(new());
        var second = cut.Find("#audio-play").ClickAsync(new());
        Engine.PlayGate.SetResult();
        await Task.WhenAll(first, second);

        Assert.Equal(["start", "play", "stop"], Engine.Calls.Where(c => c != "status"));
    }
}
