using System.Globalization;
using Headroom.Core.Audio;
using Headroom.Web.Audio;
using Microsoft.AspNetCore.Components;

namespace Headroom.Web.Tests.Fakes;

/// <summary>Records engine commands as short strings, e.g. "source:Sine:440".</summary>
public sealed class FakeAudioEngine : IAudioEngine
{
    public List<string> Calls { get; } = [];

    public List<FakePlot> Plots { get; } = [];

    public IReadOnlyList<ProcessorSpec> Chain { get; private set; } = [];

    /// <summary>When set, PlayAsync waits for it, simulating a slow interop call.</summary>
    public TaskCompletionSource? PlayGate { get; set; }

    public FakePlot Plot => Assert.Single(Plots);

    public ValueTask StartAsync() => Record("start");

    public ValueTask SetSourceAsync(SourceSpec source) => Record(source.Kind switch
    {
        SourceKind.Sine => $"source:Sine:{Num(source.FrequencyHz)}",
        SourceKind.Clip => $"source:Clip:{source.Url}:{Num(source.GainDb)}",
        _ => $"source:{source.Kind}",
    });

    public ValueTask SetToneFrequencyAsync(double frequencyHz) => Record($"tone:{Num(frequencyHz)}");

    public ValueTask SetChainAsync(IReadOnlyList<ProcessorSpec> chain)
    {
        Chain = chain;
        return Record($"chain:{chain.Count}");
    }

    public ValueTask SetMonitorAsync(MonitorPath path) => Record($"monitor:{path}");

    public ValueTask SetOutputLevelAsync(double levelDb) => Record($"output:{Num(levelDb)}");

    public double LevelMatchDb { get; private set; }

    /// <summary>The ring that sounds, or null.</summary>
    public RingSpec? Ring { get; private set; }

    public ValueTask StartRingAsync(RingSpec ring)
    {
        Ring = ring;
        return Record($"ring:{Num(ring.FrequencyHz)}");
    }

    /// <summary>When set, StopRingAsync waits for it, simulating a slow interop call.</summary>
    public TaskCompletionSource? StopRingGate { get; set; }

    public async ValueTask StopRingAsync()
    {
        if (StopRingGate is not null)
        {
            await StopRingGate.Task;
        }

        Ring = null;
        await Record("ring-stop");
    }

    public ValueTask SetLevelMatchAsync(double pathBGainDb)
    {
        LevelMatchDb = pathBGainDb;
        return Record($"match:{Num(Math.Round(pathBGainDb, 2))}");
    }

    public async ValueTask PlayAsync()
    {
        if (PlayGate is not null)
        {
            await PlayGate.Task;
        }

        await Record("play");
    }

    /// <summary>Like the real engine, stopping playback also silences the ring.</summary>
    public ValueTask StopAsync()
    {
        Ring = null;
        return Record("stop");
    }

    public ValueTask<EngineStatus> GetStatusAsync()
    {
        Calls.Add("status");
        return ValueTask.FromResult(new EngineStatus("brick-wall", 48000, "running"));
    }

    public ValueTask<IAnalyzerPlot> AttachPlotAsync(
        ElementReference host, PlotOptions options, IReadOnlyList<ProcessorSpec> bands, int selectedBand, IPlotListener? listener)
    {
        var plot = new FakePlot(options, bands, selectedBand, listener);
        Plots.Add(plot);
        return ValueTask.FromResult<IAnalyzerPlot>(plot);
    }

    public ValueTask<IAsyncDisposable> AttachMeterAsync(ElementReference host) =>
        ValueTask.FromResult<IAsyncDisposable>(new FakeWidget());

    private ValueTask Record(string call)
    {
        Calls.Add(call);
        return ValueTask.CompletedTask;
    }

    private static string Num(double value) => value.ToString(CultureInfo.InvariantCulture);

    private sealed class FakeWidget : IAsyncDisposable
    {
        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }
}

public sealed class FakePlot(PlotOptions options, IReadOnlyList<ProcessorSpec> bands, int selected, IPlotListener? listener) : IAnalyzerPlot
{
    public PlotOptions Options { get; private set; } = options;

    public IReadOnlyList<ProcessorSpec> InitialBands { get; } = bands;

    public int InitialSelected { get; } = selected;

    public IPlotListener? Listener { get; } = listener;

    public List<(IReadOnlyList<ProcessorSpec> Bands, int Selected)> SetBandsCalls { get; } = [];

    public List<int> SetSelectedCalls { get; } = [];

    public bool Disposed { get; private set; }

    public ValueTask SetBandsAsync(IReadOnlyList<ProcessorSpec> bands, int selectedBand)
    {
        SetBandsCalls.Add((bands, selectedBand));
        return ValueTask.CompletedTask;
    }

    public ValueTask SetSelectedAsync(int selectedBand)
    {
        SetSelectedCalls.Add(selectedBand);
        return ValueTask.CompletedTask;
    }

    public ValueTask SetOptionsAsync(PlotOptions options)
    {
        Options = options;
        return ValueTask.CompletedTask;
    }

    public ValueTask DisposeAsync()
    {
        Disposed = true;
        return ValueTask.CompletedTask;
    }
}
