namespace Headroom.Core.Training;

/// <summary>
/// A level of the EQ correction exercise (ADR-0007's matching ladder: frequency only, then gain,
/// then Q, then two bands). What the user does not have to find is preset on their EQ.
/// </summary>
/// <param name="Number">1-based level number.</param>
/// <param name="Summary">Short description, e.g. "1 bell · find the frequency".</param>
/// <param name="FindGain">The user sets the gain; otherwise their band starts at the right (inverse) gain.</param>
/// <param name="FindQ">The user sets Q; otherwise their band starts at the hidden Q.</param>
/// <param name="TwoBells">Two hidden bells instead of one.</param>
/// <param name="WithShelf">A hidden low or high shelf next to the bell.</param>
/// <param name="MinGainDb">Smallest hidden boost or cut.</param>
/// <param name="MaxGainDb">Largest hidden boost or cut.</param>
public sealed record CorrectionLevel(
    int Number,
    string Summary,
    bool FindGain,
    bool FindQ,
    bool TwoBells = false,
    bool WithShelf = false,
    double MinGainDb = 9,
    double MaxGainDb = 9)
{
    public const int QuestionCount = 5;
}

/// <summary>The EQ correction levels. Tuning, kept in this one place (ADR-0007).</summary>
public static class CorrectionCatalog
{
    public static IReadOnlyList<CorrectionLevel> Levels { get; } =
    [
        new(1, "1 bell · find the frequency", FindGain: false, FindQ: false),
        new(2, "1 bell · frequency and gain", FindGain: true, FindQ: false, MinGainDb: 6, MaxGainDb: 12),
        new(3, "1 bell · frequency, gain and Q", FindGain: true, FindQ: true, MinGainDb: 6, MaxGainDb: 12),
        new(4, "2 bells", FindGain: true, FindQ: true, TwoBells: true, MinGainDb: 6, MaxGainDb: 12),
        new(5, "Shelf and bell", FindGain: true, FindQ: true, WithShelf: true, MinGainDb: 6, MaxGainDb: 9),
    ];

    /// <summary>The level, or the first one when <paramref name="number"/> does not exist.</summary>
    public static CorrectionLevel Level(int number) => Levels.FirstOrDefault(l => l.Number == number) ?? Levels[0];

    public static CorrectionLevel? NextLevel(CorrectionLevel level) => Levels.FirstOrDefault(l => l.Number == level.Number + 1);

    /// <summary>
    /// Where hidden bells may sit. Pink noise covers the whole range; on music the extremes are
    /// often empty (no content below 60 Hz, little above 10 kHz), so a change there is inaudible.
    /// Band coverage detection (M3) can widen this per track.
    /// </summary>
    public static (double LowHz, double HighHz) Range(bool ownTrack, double lowestUsableHz) =>
        (Math.Max(ownTrack ? 125 : 50, lowestUsableHz), ownTrack ? 8000 : 10000);
}
