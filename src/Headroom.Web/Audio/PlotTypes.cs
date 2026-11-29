using Headroom.Core.Audio;

namespace Headroom.Web.Audio;

/// <summary>Display options of the analyzer plot. Mirrors PlotOptions in src/audio-engine/src/types.ts.</summary>
public sealed record PlotOptions(
    bool Editable,
    bool ShowCurve,
    bool ShowA,
    bool ShowB,
    double SmoothingOctaves = 1.0 / 6,
    bool PeakHold = false,
    bool ShowBands = true)
{
    /// <summary>EQ playground: both spectra, each band's curve, the summed curve and draggable band nodes.</summary>
    public static PlotOptions Equaliser { get; } = new(Editable: true, ShowCurve: true, ShowA: true, ShowB: true);

    /// <summary>A single spectrum (path A), e.g. for the tone generator.</summary>
    public static PlotOptions Spectrum { get; } = new(Editable: false, ShowCurve: false, ShowA: true, ShowB: false, ShowBands: false);
}

/// <summary>Live handle to an attached analyzer plot.</summary>
public interface IAnalyzerPlot : IAsyncDisposable
{
    /// <summary>Replaces the bands after a change made in .NET (slider, type, add/remove).</summary>
    ValueTask SetBandsAsync(IReadOnlyList<ProcessorSpec> bands, int selectedBand);

    ValueTask SetSelectedAsync(int selectedBand);

    ValueTask SetOptionsAsync(PlotOptions options);
}

/// <summary>Receives changes made directly on the plot (dragging, keyboard, wheel).</summary>
public interface IPlotListener
{
    Task OnBandSelectedAsync(int index);

    /// <param name="index">Band that changed.</param>
    /// <param name="band">Its new values; already applied to the audio.</param>
    /// <param name="final">True when the gesture has ended.</param>
    Task OnBandChangedAsync(int index, ProcessorSpec band, bool final);
}

/// <summary>Engine state, mainly for the developer playground.</summary>
public sealed record EngineStatus(string Limiter, double SampleRate, string State);
