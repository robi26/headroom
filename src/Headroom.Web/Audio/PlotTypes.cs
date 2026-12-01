using System.Text.Json.Serialization;
using Headroom.Core.Audio;

namespace Headroom.Web.Audio;

/// <summary>Colour of a plot marker, from the feedback tokens. Mirrors MarkerTone in types.ts.</summary>
[JsonConverter(typeof(JsonStringEnumConverter<MarkerTone>))]
public enum MarkerTone
{
    [JsonStringEnumMemberName("good")] Good,
    [JsonStringEnumMemberName("near")] Near,
    [JsonStringEnumMemberName("bad")] Bad,
    [JsonStringEnumMemberName("text")] Text,
}

/// <summary>A labelled vertical line at one frequency, e.g. "Answer · 2 kHz" on a result.</summary>
public sealed record PlotMarker(double FrequencyHz, string Label, MarkerTone Tone, bool Dashed = false);

/// <summary>Display options of the analyzer plot. Mirrors PlotOptions in src/audio-engine/src/types.ts.</summary>
/// <param name="Prefix">Hidden bands at the start of path B's chain (EQ correction); never drawn unless <paramref name="ShowPrefix"/>.</param>
/// <param name="ShowPrefix">Draw the prefix's curve and what is left after the user's bands.</param>
/// <param name="LockGain">Dragging and arrow keys keep each band's gain.</param>
/// <param name="LockQ">Wheel and Page Up/Down keep each band's Q.</param>
/// <param name="FromSettings">Draw curves from the band settings, not the chain (when the chain holds something else).</param>
/// <param name="Reference">A target drawn dashed in the reference colour, e.g. a hidden high-pass on reveal. Not in the chain.</param>
public sealed record PlotOptions(
    bool Editable,
    bool ShowCurve,
    bool ShowA,
    bool ShowB,
    double SmoothingOctaves = 1.0 / 6,
    bool PeakHold = false,
    bool ShowBands = true,
    IReadOnlyList<PlotMarker>? Markers = null,
    IReadOnlyList<ProcessorSpec>? Prefix = null,
    bool ShowPrefix = false,
    bool LockGain = false,
    bool LockQ = false,
    bool FromSettings = false,
    IReadOnlyList<ProcessorSpec>? Reference = null)
{
    /// <summary>EQ playground: both spectra, each band's curve, the summed curve and draggable band nodes.</summary>
    public static PlotOptions Equaliser { get; } = new(Editable: true, ShowCurve: true, ShowA: true, ShowB: true);

    /// <summary>A single spectrum (path A), e.g. for the tone generator.</summary>
    public static PlotOptions Spectrum { get; } = new(Editable: false, ShowCurve: false, ShowA: true, ShowB: false, ShowBands: false);

    /// <summary>Result of an EQ question: both spectra and the applied curve, nothing to drag.</summary>
    public static PlotOptions EqResult { get; } = new(Editable: false, ShowCurve: true, ShowA: true, ShowB: true, ShowBands: false);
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
