namespace Headroom.Core.Audio;

/// <summary>
/// Loudness matching for EQ questions on pink noise (ADR-0008). A boost makes B louder, and "louder"
/// would give the answer away, so path B gets a gain that brings it back to the loudness of A.
/// <para>
/// For pink noise this is computed analytically rather than by rendering: pink noise has the same
/// power in every octave, so the K-weighted loudness (ITU-R BS.1770, the basis of LUFS) of A and B
/// is the K-weighted power response averaged over a log-spaced frequency grid.
/// </para>
/// </summary>
public static class LoudnessMatch
{
    /// <summary>The audio engine runs its graph at this rate (GRAPH_SAMPLE_RATE in engine.ts), so the bell computed here is the one heard.</summary>
    public const double SampleRate = 48000;
    private const int Points = 480;
    private const double LowHz = 20;
    private const double HighHz = 20000;

    /// <summary>Gain in dB for path B so pink noise through <paramref name="chain"/> is as loud as without it.</summary>
    public static double PinkNoiseGainDb(IReadOnlyList<ProcessorSpec> chain)
    {
        ArgumentNullException.ThrowIfNull(chain);
        if (chain.Count == 0)
        {
            return 0;
        }

        var filters = chain.SelectMany(spec => Biquad.Stages(spec, SampleRate)).ToArray();
        double dry = 0, wet = 0;
        for (var i = 0; i < Points; i++)
        {
            var hz = LowHz * Math.Pow(HighHz / LowHz, (i + 0.5) / Points);
            var k = KWeighting.Power(hz, SampleRate);
            var h = 1.0;
            foreach (var filter in filters)
            {
                h *= filter.Power(hz, SampleRate);
            }

            dry += k;
            wet += k * h;
        }

        return -10 * Math.Log10(wet / dry);
    }

    /// <summary>The two-stage K-weighting filter of ITU-R BS.1770-4 at 48 kHz.</summary>
    private static class KWeighting
    {
        private static readonly Biquad Shelf = new(1.53512485958697, -2.69169618940638, 1.19839281085285, 1, -1.69065929318241, 0.73248077421585);
        private static readonly Biquad HighPass = new(1, -2, 1, 1, -1.99004745483398, 0.99007225036621);

        public static double Power(double hz, double sampleRate) => Shelf.Power(hz, sampleRate) * HighPass.Power(hz, sampleRate);
    }
}

/// <summary>
/// A biquad's coefficients. <see cref="From"/> uses the Audio EQ Cookbook formulas, the same ones
/// as Web Audio's BiquadFilterNode (shelves with slope S = 1), so responses match what is heard.
/// </summary>
public readonly record struct Biquad(double B0, double B1, double B2, double A0, double A1, double A2)
{
    /// <summary>The biquads that make up <paramref name="spec"/>: two for the 24 dB/octave high-pass, one otherwise.</summary>
    public static IReadOnlyList<Biquad> Stages(ProcessorSpec spec, double sampleRate)
    {
        ArgumentNullException.ThrowIfNull(spec);
        return spec.Kind == FilterKind.HighPass24
            ? [.. HighPass.Butterworth4Qs.Select(q => HighPassStage(spec.FrequencyHz, q, sampleRate))]
            : [From(spec, sampleRate)];
    }

    /// <summary>One biquad. Not for the 24 dB/octave high-pass, which has two: use <see cref="Stages"/>.</summary>
    public static Biquad From(ProcessorSpec spec, double sampleRate)
    {
        ArgumentNullException.ThrowIfNull(spec);
        if (spec.Kind == FilterKind.HighPass24)
        {
            throw new ArgumentException("A 24 dB/octave high-pass has two stages; use Stages().", nameof(spec));
        }

        if (spec.Kind == FilterKind.HighPass)
        {
            return HighPassStage(spec.FrequencyHz, spec.Q, sampleRate);
        }

        var a = Math.Pow(10, spec.GainDb / 40);
        var w0 = 2 * Math.PI * spec.FrequencyHz / sampleRate;
        var cos = Math.Cos(w0);
        var sin = Math.Sin(w0);
        switch (spec.Kind)
        {
            case FilterKind.LowShelf:
            {
                var alpha2 = 2 * Math.Sqrt(a) * (sin / 2 * Math.Sqrt(2));
                return new Biquad(
                    a * ((a + 1) - ((a - 1) * cos) + alpha2),
                    2 * a * ((a - 1) - ((a + 1) * cos)),
                    a * ((a + 1) - ((a - 1) * cos) - alpha2),
                    (a + 1) + ((a - 1) * cos) + alpha2,
                    -2 * ((a - 1) + ((a + 1) * cos)),
                    (a + 1) + ((a - 1) * cos) - alpha2);
            }

            case FilterKind.HighShelf:
            {
                var alpha2 = 2 * Math.Sqrt(a) * (sin / 2 * Math.Sqrt(2));
                return new Biquad(
                    a * ((a + 1) + ((a - 1) * cos) + alpha2),
                    -2 * a * ((a - 1) + ((a + 1) * cos)),
                    a * ((a + 1) + ((a - 1) * cos) - alpha2),
                    (a + 1) - ((a - 1) * cos) + alpha2,
                    2 * ((a - 1) - ((a + 1) * cos)),
                    (a + 1) - ((a - 1) * cos) - alpha2);
            }

            default:
            {
                var alpha = sin / (2 * spec.Q);
                return new Biquad(1 + (alpha * a), -2 * cos, 1 - (alpha * a), 1 + (alpha / a), -2 * cos, 1 - (alpha / a));
            }
        }
    }

    private static Biquad HighPassStage(double cornerHz, double q, double sampleRate)
    {
        var w0 = 2 * Math.PI * cornerHz / sampleRate;
        var cos = Math.Cos(w0);
        var alpha = Math.Sin(w0) / (2 * q);
        return new Biquad((1 + cos) / 2, -(1 + cos), (1 + cos) / 2, 1 + alpha, -2 * cos, 1 - alpha);
    }

    /// <summary>Squared magnitude |H(f)|².</summary>
    public double Power(double hz, double sampleRate)
    {
        var w = 2 * Math.PI * hz / sampleRate;
        double c1 = Math.Cos(w), s1 = Math.Sin(w), c2 = Math.Cos(2 * w), s2 = Math.Sin(2 * w);
        var nr = B0 + (B1 * c1) + (B2 * c2);
        var ni = -((B1 * s1) + (B2 * s2));
        var dr = A0 + (A1 * c1) + (A2 * c2);
        var di = -((A1 * s1) + (A2 * s2));
        return ((nr * nr) + (ni * ni)) / ((dr * dr) + (di * di));
    }

    public double MagnitudeDb(double hz, double sampleRate) => 10 * Math.Log10(Power(hz, sampleRate));
}
