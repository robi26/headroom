using Headroom.Core.Frequencies;

namespace Headroom.Core.Training;

/// <summary>
/// The exercises of M2 and their levels. Level contents are tuning (ADR-0007), kept in this one place.
/// Third-octave bands, smaller gains and automatic promotion follow in M3.
/// </summary>
public static class ExerciseCatalog
{
    /// <summary>Three bands two octaves apart: an easy start where the options sound clearly different.</summary>
    private static readonly IReadOnlyList<OctaveBand> ThreeBands = [OctaveBands.Iso[3], OctaveBands.Iso[5], OctaveBands.Iso[7]];

    /// <summary>125 Hz to 8 kHz: the octaves where most instruments live, without the extremes.</summary>
    private static readonly IReadOnlyList<OctaveBand> MiddleOctaves = [.. OctaveBands.Iso.Skip(2).Take(7)];

    /// <summary>Exercises where the answer is a band (ADR-0007); they share the question page.</summary>
    public static IReadOnlyList<ExerciseKind> Kinds { get; } = [ExerciseKind.FrequencyRecognition, ExerciseKind.EqBandId];

    /// <summary>Every exercise, including EQ correction with its own page and levels (<see cref="CorrectionCatalog"/>).</summary>
    public static IReadOnlyList<ExerciseKind> AllKinds { get; } = [.. Kinds, ExerciseKind.EqCorrection, ExerciseKind.RingOut, ExerciseKind.HighPass];

    public static IReadOnlyList<ExerciseLevel> FrequencyLevels { get; } =
    [
        new(ExerciseKind.FrequencyRecognition, 1, "3 bands", ThreeBands, PartialCredit: false),
        new(ExerciseKind.FrequencyRecognition, 2, "7 octave bands", MiddleOctaves),
        new(ExerciseKind.FrequencyRecognition, 3, "10 octave bands", OctaveBands.Iso),
    ];

    public static IReadOnlyList<ExerciseLevel> EqLevels { get; } =
    [
        new(ExerciseKind.EqBandId, 1, "3 bands", ThreeBands, GainDb: 12, PartialCredit: false),
        new(ExerciseKind.EqBandId, 2, "10 octave bands", OctaveBands.Iso, GainDb: 12),
        new(ExerciseKind.EqBandId, 3, "10 octave bands", OctaveBands.Iso, GainDb: 12, WithCuts: true),
        new(ExerciseKind.EqBandId, 4, "10 octave bands", OctaveBands.Iso, GainDb: 6, WithCuts: true),
    ];

    public static IReadOnlyList<ExerciseLevel> Levels(ExerciseKind kind) =>
        kind == ExerciseKind.EqBandId ? EqLevels : FrequencyLevels;

    /// <summary>The level, or the first one when <paramref name="number"/> does not exist.</summary>
    public static ExerciseLevel Level(ExerciseKind kind, int number)
    {
        var levels = Levels(kind);
        return levels.FirstOrDefault(l => l.Number == number) ?? levels[0];
    }

    /// <summary>The level after this one, or null at the top.</summary>
    public static ExerciseLevel? NextLevel(ExerciseLevel level) =>
        Levels(level.Kind).FirstOrDefault(l => l.Number == level.Number + 1);

    public static string Name(ExerciseKind kind) => kind switch
    {
        ExerciseKind.EqBandId => "EQ boost/cut ID",
        ExerciseKind.EqCorrection => "EQ correction",
        ExerciseKind.RingOut => "Ring out",
        ExerciseKind.HighPass => "High-pass",
        _ => "Frequency recognition",
    };

    public static string Description(ExerciseKind kind) => kind switch
    {
        ExerciseKind.EqBandId => "One band of an EQ is boosted or cut on pink noise. Compare with the original and name the band.",
        ExerciseKind.EqCorrection => "A hidden EQ has changed the sound. Set your own EQ until it sounds like the original again, then see how close you got.",
        ExerciseKind.RingOut => "A ring builds up like feedback through a wedge or the PA. Sweep a narrow notch onto it and pull it before it takes over.",
        ExerciseKind.HighPass => "A channel's high-pass filter is set somewhere. Sweep your HPF until your channel sounds the same, the way you set HPFs at soundcheck.",
        _ => "Hear a sine tone and name its octave band. Builds the frequency map every mixing decision starts from.",
    };

    /// <summary>URL segment, e.g. "eq-band" in train/eq-band.</summary>
    public static string Slug(ExerciseKind kind) => kind switch
    {
        ExerciseKind.EqBandId => "eq-band",
        ExerciseKind.EqCorrection => "eq-correction",
        ExerciseKind.RingOut => "ring-out",
        ExerciseKind.HighPass => "high-pass",
        _ => "frequency",
    };

    public static bool TryParseSlug(string? slug, out ExerciseKind kind)
    {
        foreach (var candidate in AllKinds)
        {
            if (string.Equals(Slug(candidate), slug, StringComparison.OrdinalIgnoreCase))
            {
                kind = candidate;
                return true;
            }
        }

        kind = default;
        return false;
    }
}
