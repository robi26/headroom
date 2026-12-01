namespace Headroom.Core.Audio;

/// <summary>
/// Magnitude response of an EQ chain, computed with the same biquads the engine uses (ADR-0003).
/// Used to score EQ correction and matching (ADR-0007): curves are compared at log-spaced points
/// from 20 Hz to 20 kHz, so every octave counts equally.
/// </summary>
public static class EqCurve
{
    public const double LowHz = 20;
    public const double HighHz = 20000;
    public const int Points = 480;

    /// <summary>Response in dB of the whole chain at <paramref name="hz"/>.</summary>
    public static double ResponseDb(IEnumerable<ProcessorSpec> chain, double hz)
    {
        ArgumentNullException.ThrowIfNull(chain);
        return chain.SelectMany(spec => Biquad.Stages(spec, LoudnessMatch.SampleRate)).Sum(b => b.MagnitudeDb(hz, LoudnessMatch.SampleRate));
    }

    /// <summary>RMS of the chain's response in dB over the log-spaced grid: 0 for a flat chain.</summary>
    public static double RmsDb(IReadOnlyList<ProcessorSpec> chain)
    {
        ArgumentNullException.ThrowIfNull(chain);
        if (chain.Count == 0)
        {
            return 0;
        }

        var filters = chain.SelectMany(spec => Biquad.Stages(spec, LoudnessMatch.SampleRate)).ToArray();
        var sum = 0.0;
        for (var i = 0; i < Points; i++)
        {
            var hz = GridHz(i);
            var db = filters.Sum(f => f.MagnitudeDb(hz, LoudnessMatch.SampleRate));
            sum += db * db;
        }

        return Math.Sqrt(sum / Points);
    }

    /// <summary>The i-th point of the log-spaced grid.</summary>
    public static double GridHz(int i) => LowHz * Math.Pow(HighHz / LowHz, (i + 0.5) / Points);
}
