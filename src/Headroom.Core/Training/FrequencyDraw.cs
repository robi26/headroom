using Headroom.Core.Eq;

namespace Headroom.Core.Training;

/// <summary>Seeded frequency draws for exercises.</summary>
public static class FrequencyDraw
{
    /// <summary>Margin against rounding, so a rounded draw still keeps the distance.</summary>
    private const double SafetyOctaves = 0.01;

    /// <summary>
    /// A frequency between <paramref name="lowHz"/> and <paramref name="highHz"/>, uniform on a log
    /// scale, at least <paramref name="minOctaves"/> from every frequency in <paramref name="avoidHz"/>,
    /// rounded like the EQ rounds. Drawn from the allowed intervals directly, so it never has to give up
    /// and never depends on a frequency it avoids in a way that could be worked back.
    /// </summary>
    /// <exception cref="ArgumentException">No frequency in the range keeps the distance.</exception>
    public static double LogUniformAvoiding(SeededRandom random, double lowHz, double highHz, IEnumerable<double> avoidHz, double minOctaves)
    {
        ArgumentNullException.ThrowIfNull(random);
        ArgumentNullException.ThrowIfNull(avoidHz);
        var allowed = new List<(double Low, double High)> { (Math.Log2(lowHz), Math.Log2(highHz)) };
        var margin = minOctaves + SafetyOctaves;
        foreach (var hz in avoidHz)
        {
            var (from, to) = (Math.Log2(hz) - margin, Math.Log2(hz) + margin);
            allowed = [.. allowed.SelectMany(i => Cut(i, from, to))];
        }

        var total = allowed.Sum(i => i.High - i.Low);
        if (total <= 0)
        {
            throw new ArgumentException($"No frequency between {lowHz} and {highHz} Hz is {minOctaves} octaves from the others.", nameof(avoidHz));
        }

        var pick = random.NextDouble() * total;
        foreach (var (low, high) in allowed)
        {
            if (pick <= high - low)
            {
                return EqBands.RoundFrequency(Math.Pow(2, low + pick));
            }

            pick -= high - low;
        }

        return EqBands.RoundFrequency(Math.Pow(2, allowed[^1].High));
    }

    private static IEnumerable<(double Low, double High)> Cut((double Low, double High) interval, double from, double to)
    {
        if (to <= interval.Low || from >= interval.High)
        {
            yield return interval;
            yield break;
        }

        if (from > interval.Low)
        {
            yield return (interval.Low, from);
        }

        if (to < interval.High)
        {
            yield return (to, interval.High);
        }
    }
}
