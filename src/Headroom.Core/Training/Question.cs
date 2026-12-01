using Headroom.Core.Audio;

namespace Headroom.Core.Training;

/// <summary>
/// One question (ADR-0007): what plays on path A (reference) and path B (processed), and the
/// correct answer. Frequency questions play the tone on A and have no chain.
/// </summary>
/// <param name="Kind">Exercise type.</param>
/// <param name="Index">0-based position in the session.</param>
/// <param name="BandIndex">Correct answer: index into the session's answer bands.</param>
/// <param name="FrequencyHz">Tone frequency, or centre of the changed EQ band.</param>
/// <param name="Direction">Boost or cut (EQ questions only).</param>
/// <param name="GainDb">Signed gain of the EQ band; 0 for frequency questions.</param>
/// <param name="Q">Q of the EQ band.</param>
public sealed record Question(
    ExerciseKind Kind,
    int Index,
    int BandIndex,
    double FrequencyHz,
    GainDirection? Direction = null,
    double GainDb = 0,
    double Q = ExerciseLevel.BellQ)
{
    public SourceSpec Source => Kind == ExerciseKind.EqBandId ? SourceSpec.PinkNoise : SourceSpec.Sine(FrequencyHz);

    /// <summary>Chain of path B.</summary>
    public IReadOnlyList<ProcessorSpec> Chain =>
        Kind == ExerciseKind.EqBandId ? [new ProcessorSpec(FilterKind.Peaking, FrequencyHz, GainDb, Q)] : [];

    /// <summary>The path the question starts on: B (changed) for EQ, A (the dry tone) for frequency questions.</summary>
    public MonitorPath StartPath => Kind == ExerciseKind.EqBandId ? MonitorPath.B : MonitorPath.A;
}

/// <summary>What the user picked.</summary>
/// <param name="BandIndex">Index into the session's answer bands.</param>
/// <param name="Direction">Boost or cut, when the level asks for it.</param>
public sealed record Answer(int BandIndex, GainDirection? Direction = null);
