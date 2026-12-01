using Headroom.Core.Audio;
using Microsoft.AspNetCore.Components;

namespace Headroom.Web.Audio;

/// <summary>
/// Narrow command interface to the TypeScript audio engine (ADR-0003).
/// C# sends high-level commands; samples and animation frames never cross interop.
/// Commands other than <see cref="StartAsync"/> work before the engine is started: they
/// configure what will play.
/// </summary>
public interface IAudioEngine
{
    /// <summary>Creates or resumes the AudioContext. Call from a user gesture (browser autoplay policy).</summary>
    ValueTask StartAsync();

    ValueTask SetSourceAsync(SourceSpec source);

    /// <summary>Glides a playing sine to a new frequency (tone generator).</summary>
    ValueTask SetToneFrequencyAsync(double frequencyHz);

    /// <summary>Sets the processing chain of path B.</summary>
    ValueTask SetChainAsync(IReadOnlyList<ProcessorSpec> chain);

    /// <summary>Crossfades to path A (original) or B (processed).</summary>
    ValueTask SetMonitorAsync(MonitorPath path);

    /// <summary>
    /// Gain of path B in dB that makes A and B equally loud (ADR-0008); 0 turns matching off.
    /// Spectra are measured before this gain.
    /// </summary>
    ValueTask SetLevelMatchAsync(double pathBGainDb);

    /// <summary>Starts a feedback-like ring through path B's chain, replacing one that sounds (ADR-0013).</summary>
    ValueTask StartRingAsync(RingSpec ring);

    /// <summary>Lets the ring die away.</summary>
    ValueTask StopRingAsync();

    /// <summary>Master output level from the listening setup (ADR-0008).</summary>
    ValueTask SetOutputLevelAsync(double levelDb);

    ValueTask PlayAsync();

    ValueTask StopAsync();

    ValueTask<EngineStatus> GetStatusAsync();

    /// <summary>
    /// Attaches the analyzer plot (ADR-0010) to an empty element. With <see cref="PlotOptions.Editable"/>
    /// the plot owns the chain of path B and reports band changes to <paramref name="listener"/>.
    /// </summary>
    ValueTask<IAnalyzerPlot> AttachPlotAsync(
        ElementReference host,
        PlotOptions options,
        IReadOnlyList<ProcessorSpec> bands,
        int selectedBand,
        IPlotListener? listener);

    /// <summary>Attaches the output level meter to an empty element.</summary>
    ValueTask<IAsyncDisposable> AttachMeterAsync(ElementReference host);
}
