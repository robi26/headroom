using Headroom.Core.Audio;

namespace Headroom.Core.Eq;

/// <summary>Operations on the list of EQ bands. Lists are treated as immutable.</summary>
public static class EqBands
{
    /// <summary>Four flat bands: low shelf, two bells, high shelf.</summary>
    public static IReadOnlyList<ProcessorSpec> Default { get; } =
    [
        new(FilterKind.LowShelf, 100, 0, EqLimits.DefaultQ),
        new(FilterKind.Peaking, 500, 0, EqLimits.DefaultQ),
        new(FilterKind.Peaking, 2000, 0, EqLimits.DefaultQ),
        new(FilterKind.HighShelf, 8000, 0, EqLimits.DefaultQ),
    ];

    public static ProcessorSpec Clamp(ProcessorSpec band)
    {
        ArgumentNullException.ThrowIfNull(band);
        return band with
        {
            FrequencyHz = Math.Clamp(band.FrequencyHz, EqLimits.MinFrequencyHz, EqLimits.MaxFrequencyHz),
            GainDb = Math.Clamp(band.GainDb, -EqLimits.MaxGainDb, EqLimits.MaxGainDb),
            Q = Math.Clamp(band.Q, EqLimits.MinQ, EqLimits.MaxQ),
        };
    }

    public static bool CanAdd(IReadOnlyCollection<ProcessorSpec> bands) => bands.Count < EqLimits.MaxBands;

    public static bool CanRemove(IReadOnlyCollection<ProcessorSpec> bands) => bands.Count > EqLimits.MinBands;

    /// <summary>
    /// Adds a flat one-octave bell in the middle of the largest gap on the log frequency axis,
    /// keeping the bands ordered by frequency.
    /// </summary>
    /// <returns>The new list and the index of the added band.</returns>
    public static (IReadOnlyList<ProcessorSpec> Bands, int Index) Add(IReadOnlyList<ProcessorSpec> bands)
    {
        ArgumentNullException.ThrowIfNull(bands);
        if (!CanAdd(bands))
        {
            throw new InvalidOperationException($"An EQ has at most {EqLimits.MaxBands} bands.");
        }

        var edges = bands.Select(b => Math.Log10(b.FrequencyHz))
            .Append(Math.Log10(EqLimits.MinFrequencyHz))
            .Append(Math.Log10(EqLimits.MaxFrequencyHz))
            .Order()
            .ToList();

        var bestGap = -1.0;
        var centre = 3.0;
        for (var i = 1; i < edges.Count; i++)
        {
            var gap = edges[i] - edges[i - 1];
            if (gap > bestGap)
            {
                bestGap = gap;
                centre = (edges[i] + edges[i - 1]) / 2;
            }
        }

        var added = new ProcessorSpec(FilterKind.Peaking, RoundFrequency(Math.Pow(10, centre)), 0, EqLimits.DefaultQ);
        var index = bands.Count(b => b.FrequencyHz <= added.FrequencyHz);
        var result = bands.ToList();
        result.Insert(index, added);
        return (result, index);
    }

    public static IReadOnlyList<ProcessorSpec> Remove(IReadOnlyList<ProcessorSpec> bands, int index)
    {
        ArgumentNullException.ThrowIfNull(bands);
        if (!CanRemove(bands))
        {
            throw new InvalidOperationException($"An EQ keeps at least {EqLimits.MinBands} band.");
        }

        ArgumentOutOfRangeException.ThrowIfNegative(index);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(index, bands.Count);
        var result = bands.ToList();
        result.RemoveAt(index);
        return result;
    }

    public static IReadOnlyList<ProcessorSpec> Replace(IReadOnlyList<ProcessorSpec> bands, int index, ProcessorSpec band)
    {
        ArgumentNullException.ThrowIfNull(bands);
        ArgumentOutOfRangeException.ThrowIfNegative(index);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(index, bands.Count);
        var result = bands.ToList();
        result[index] = Clamp(band);
        return result;
    }

    /// <summary>0.1 Hz below 100 Hz, 1 Hz below 1 kHz, 10 Hz above (same as the TypeScript plot).</summary>
    public static double RoundFrequency(double hz)
    {
        var step = hz < 100 ? 0.1 : hz < 1000 ? 1 : 10;
        return Math.Round(Math.Round(hz / step) * step, 1);
    }
}
