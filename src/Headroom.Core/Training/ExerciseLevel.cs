using System.Globalization;
using Headroom.Core.Frequencies;

namespace Headroom.Core.Training;

/// <summary>
/// One step of an exercise's difficulty ladder (ADR-0007). Each step changes one thing:
/// the band grid, the gain, or whether cuts are asked.
/// </summary>
/// <param name="Kind">Exercise this level belongs to.</param>
/// <param name="Number">1-based level number.</param>
/// <param name="BandsName">Short name of the answer grid, e.g. "3 bands" or "octave bands".</param>
/// <param name="Bands">Answer options, low to high. Questions are drawn from these.</param>
/// <param name="GainDb">Size of the boost or cut (EQ exercises).</param>
/// <param name="WithCuts">Cuts as well as boosts; the user then also names the direction.</param>
/// <param name="PartialCredit">Points for a neighbouring band. Off when bands are far apart, where a neighbour is not close.</param>
public sealed record ExerciseLevel(
    ExerciseKind Kind,
    int Number,
    string BandsName,
    IReadOnlyList<OctaveBand> Bands,
    double GainDb = 0,
    bool WithCuts = false,
    bool PartialCredit = true)
{
    /// <summary>Q of the bell in EQ exercises: one octave wide, so it sits within one answer band.</summary>
    public const double BellQ = 1.41;

    /// <summary>"3 bands · +12 dB · pink noise".</summary>
    public string Summary => Kind switch
    {
        ExerciseKind.EqBandId => $"{BandsName} · {(WithCuts ? "±" : "+")}{GainDb.ToString(CultureInfo.InvariantCulture)} dB · pink noise",
        _ => $"{BandsName} · sine tone",
    };

    /// <summary>The bands this playback device can reproduce (ADR-0008: small speakers skip the lowest octaves).</summary>
    public IReadOnlyList<OctaveBand> BandsFor(double lowestUsableHz) =>
        [.. Bands.Where(b => b.CenterHz >= lowestUsableHz)];
}
