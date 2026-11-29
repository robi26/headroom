using Bunit;
using Headroom.Core.Audio;
using Headroom.Web.Audio;
using Headroom.Web.Pages;
using Microsoft.Extensions.DependencyInjection;

namespace Headroom.Web.Tests;

public class PlaygroundTests : BunitContext
{
    private readonly FakeAudioEngine _engine = new();

    public PlaygroundTests() => Services.AddSingleton<IAudioEngine>(_engine);

    [Fact]
    public void Start_audio_sets_up_source_chain_and_monitor()
    {
        var cut = Render<Playground>();

        cut.Find("#audio-start").Click();

        Assert.Equal(["start", "source:PinkNoise", "chain:1", "monitor:A"], _engine.Calls);
        Assert.Contains("Audio ready", cut.Find("[role=status]").TextContent);
    }

    [Fact]
    public void Switching_to_B_while_playing_crossfades_without_restarting()
    {
        var cut = Render<Playground>();
        cut.Find("#audio-start").Click();
        cut.Find("#audio-play").Click();
        _engine.Calls.Clear();

        cut.FindAll("[aria-label=Monitor] button")[1].Click();

        Assert.Equal(["monitor:B"], _engine.Calls);
        Assert.Contains("path B", cut.Find("[role=status]").TextContent);
    }

    [Fact]
    public async Task Leaving_the_page_while_playing_stops_playback()
    {
        var cut = Render<Playground>();
        cut.Find("#audio-start").Click();
        cut.Find("#audio-play").Click();
        _engine.Calls.Clear();

        await DisposeComponentsAsync();

        Assert.Equal(["stop"], _engine.Calls);
    }

    [Fact]
    public async Task Leaving_the_page_while_stopped_sends_nothing()
    {
        var cut = Render<Playground>();
        cut.Find("#audio-start").Click();
        _engine.Calls.Clear();

        await DisposeComponentsAsync();

        Assert.Empty(_engine.Calls);
    }

    [Fact]
    public async Task Leaving_the_page_while_Play_is_in_flight_still_stops_playback()
    {
        var cut = Render<Playground>();
        cut.Find("#audio-start").Click();
        _engine.Calls.Clear();
        _engine.PlayGate = new TaskCompletionSource();

        var click = cut.Find("#audio-play").ClickAsync(new());
        var disposing = DisposeComponentsAsync();
        Assert.False(disposing.IsCompleted);

        _engine.PlayGate.SetResult();
        await click;
        await disposing;

        Assert.Equal(["play", "stop"], _engine.Calls);
    }

    private sealed class FakeAudioEngine : IAudioEngine
    {
        public List<string> Calls { get; } = [];

        /// <summary>When set, PlayAsync waits for it, simulating a slow interop call.</summary>
        public TaskCompletionSource? PlayGate { get; set; }

        public ValueTask StartAsync() => Record("start");

        public ValueTask SetSourceAsync(SourceSpec source) => Record($"source:{source.Kind}");

        public ValueTask SetChainAsync(IReadOnlyList<ProcessorSpec> chain) => Record($"chain:{chain.Count}");

        public ValueTask SetMonitorAsync(MonitorPath path) => Record($"monitor:{path}");

        public async ValueTask PlayAsync()
        {
            if (PlayGate is not null)
            {
                await PlayGate.Task;
            }

            await Record("play");
        }

        public ValueTask StopAsync() => Record("stop");

        private ValueTask Record(string call)
        {
            Calls.Add(call);
            return ValueTask.CompletedTask;
        }
    }
}
