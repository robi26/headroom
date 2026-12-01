using Headroom.Core.Audio;
using Microsoft.AspNetCore.Components;
using Microsoft.JSInterop;

namespace Headroom.Web.Audio;

/// <summary>JS interop implementation of <see cref="IAudioEngine"/> over wwwroot/js/audio-engine.js.</summary>
public sealed class AudioEngine(IJSRuntime js) : IAudioEngine, IAsyncDisposable
{
    private const string ModulePath = "./js/audio-engine.js";

    private Task<(IJSObjectReference Module, IJSObjectReference Engine)>? _created;

    public async ValueTask StartAsync() => await (await EngineAsync()).InvokeVoidAsync("start");

    public async ValueTask SetSourceAsync(SourceSpec source) =>
        await (await EngineAsync()).InvokeVoidAsync("setSource", source);

    public async ValueTask SetToneFrequencyAsync(double frequencyHz) =>
        await (await EngineAsync()).InvokeVoidAsync("setToneFrequency", frequencyHz);

    public async ValueTask SetChainAsync(IReadOnlyList<ProcessorSpec> chain) =>
        await (await EngineAsync()).InvokeVoidAsync("setChain", chain);

    public async ValueTask SetMonitorAsync(MonitorPath path) =>
        await (await EngineAsync()).InvokeVoidAsync("setMonitor", path);

    public async ValueTask SetLevelMatchAsync(double pathBGainDb) =>
        await (await EngineAsync()).InvokeVoidAsync("setLevelMatch", pathBGainDb);

    public async ValueTask StartRingAsync(RingSpec ring) =>
        await (await EngineAsync()).InvokeVoidAsync("startRing", ring);

    public async ValueTask StopRingAsync() =>
        await (await EngineAsync()).InvokeVoidAsync("stopRing");

    public async ValueTask SetOutputLevelAsync(double levelDb) =>
        await (await EngineAsync()).InvokeVoidAsync("setOutputLevel", levelDb);

    public async ValueTask PlayAsync() => await (await EngineAsync()).InvokeVoidAsync("play");

    public async ValueTask StopAsync() => await (await EngineAsync()).InvokeVoidAsync("stop");

    public async ValueTask<EngineStatus> GetStatusAsync() =>
        await (await EngineAsync()).InvokeAsync<EngineStatus>("getStatus");

    public async ValueTask<IAnalyzerPlot> AttachPlotAsync(
        ElementReference host,
        PlotOptions options,
        IReadOnlyList<ProcessorSpec> bands,
        int selectedBand,
        IPlotListener? listener)
    {
        var (module, engine) = await CreatedAsync();
        var callbacks = listener is null ? null : DotNetObjectReference.Create(new PlotCallbacks(listener));
        try
        {
            var plot = await module.InvokeAsync<IJSObjectReference>("attachPlot", engine, host, callbacks, options, bands, selectedBand);
            return new JsAnalyzerPlot(plot, callbacks);
        }
        catch
        {
            callbacks?.Dispose();
            throw;
        }
    }

    public async ValueTask<IAsyncDisposable> AttachMeterAsync(ElementReference host)
    {
        var (module, engine) = await CreatedAsync();
        var meter = await module.InvokeAsync<IJSObjectReference>("attachMeter", engine, host);
        return new JsWidget(meter);
    }

    public async ValueTask DisposeAsync()
    {
        if (_created is not { IsCompletedSuccessfully: true })
        {
            return;
        }

        var (module, engine) = _created.Result;
        try
        {
            await engine.InvokeVoidAsync("dispose");
            await engine.DisposeAsync();
            await module.DisposeAsync();
        }
        catch (JSDisconnectedException)
        {
            // The page is going away; nothing left to clean up.
        }
    }

    private async Task<IJSObjectReference> EngineAsync() => (await CreatedAsync()).Engine;

    /// <summary>
    /// Imports the module and creates the one JS engine. The task itself is cached, so calls that
    /// arrive while the import is still running (a page command and a widget attaching at the same
    /// time) share it instead of each creating an engine of their own. A failed attempt is retried.
    /// </summary>
    private Task<(IJSObjectReference Module, IJSObjectReference Engine)> CreatedAsync()
    {
        if (_created is null || _created.IsFaulted || _created.IsCanceled)
        {
            _created = CreateAsync();
        }

        return _created;
    }

    private async Task<(IJSObjectReference Module, IJSObjectReference Engine)> CreateAsync()
    {
        var module = await js.InvokeAsync<IJSObjectReference>("import", ModulePath);
        var engine = await module.InvokeAsync<IJSObjectReference>("createEngine");
        return (module, engine);
    }

    /// <summary>Receives calls from the TypeScript plot and forwards them to the listener.</summary>
    private sealed class PlotCallbacks(IPlotListener listener)
    {
        [JSInvokable]
        public Task OnBandSelected(int index) => listener.OnBandSelectedAsync(index);

        [JSInvokable]
        public Task OnBandChanged(int index, ProcessorSpec band) => listener.OnBandChangedAsync(index, band, final: false);

        [JSInvokable]
        public Task OnBandChangeEnded(int index, ProcessorSpec band) => listener.OnBandChangedAsync(index, band, final: true);
    }

    private class JsWidget(IJSObjectReference widget) : IAsyncDisposable
    {
        protected IJSObjectReference Widget { get; } = widget;

        public virtual async ValueTask DisposeAsync()
        {
            try
            {
                await Widget.InvokeVoidAsync("dispose");
                await Widget.DisposeAsync();
            }
            catch (JSDisconnectedException)
            {
                // The page is going away.
            }
        }
    }

    private sealed class JsAnalyzerPlot(IJSObjectReference plot, DotNetObjectReference<PlotCallbacks>? callbacks)
        : JsWidget(plot), IAnalyzerPlot
    {
        public ValueTask SetBandsAsync(IReadOnlyList<ProcessorSpec> bands, int selectedBand) =>
            Widget.InvokeVoidAsync("setBands", bands, selectedBand);

        public ValueTask SetSelectedAsync(int selectedBand) => Widget.InvokeVoidAsync("setSelected", selectedBand);

        public ValueTask SetOptionsAsync(PlotOptions options) => Widget.InvokeVoidAsync("setOptions", options);

        public override async ValueTask DisposeAsync()
        {
            await base.DisposeAsync();
            callbacks?.Dispose();
        }
    }
}
