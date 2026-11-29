using Headroom.Core.Audio;
using Microsoft.JSInterop;

namespace Headroom.Web.Audio;

/// <summary>JS interop implementation of <see cref="IAudioEngine"/> over wwwroot/js/audio-engine.js.</summary>
public sealed class AudioEngine(IJSRuntime js) : IAudioEngine, IAsyncDisposable
{
    private const string ModulePath = "./js/audio-engine.js";

    private IJSObjectReference? _module;
    private IJSObjectReference? _engine;

    public async ValueTask StartAsync() => await (await EngineAsync()).InvokeVoidAsync("start");

    public async ValueTask SetSourceAsync(SourceSpec source) =>
        await (await EngineAsync()).InvokeVoidAsync("setSource", source);

    public async ValueTask SetChainAsync(IReadOnlyList<ProcessorSpec> chain) =>
        await (await EngineAsync()).InvokeVoidAsync("setChain", chain);

    public async ValueTask SetMonitorAsync(MonitorPath path) =>
        await (await EngineAsync()).InvokeVoidAsync("setMonitor", path);

    public async ValueTask PlayAsync() => await (await EngineAsync()).InvokeVoidAsync("play");

    public async ValueTask StopAsync() => await (await EngineAsync()).InvokeVoidAsync("stop");

    public async ValueTask DisposeAsync()
    {
        try
        {
            if (_engine is not null)
            {
                await _engine.InvokeVoidAsync("dispose");
                await _engine.DisposeAsync();
            }

            if (_module is not null)
            {
                await _module.DisposeAsync();
            }
        }
        catch (JSDisconnectedException)
        {
            // The page is going away; nothing left to clean up.
        }
    }

    private async ValueTask<IJSObjectReference> EngineAsync()
    {
        if (_engine is not null)
        {
            return _engine;
        }

        _module ??= await js.InvokeAsync<IJSObjectReference>("import", ModulePath);
        _engine = await _module.InvokeAsync<IJSObjectReference>("createEngine");
        return _engine;
    }
}
