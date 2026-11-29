namespace Headroom.Core.Frequencies;

/// <summary>ISO octave bands used as answer options (ADR-0007).</summary>
public static class OctaveBands
{
    /// <summary>The ten ISO octave bands from 31.5 Hz to 16 kHz.</summary>
    public static IReadOnlyList<OctaveBand> Iso { get; } =
    [
        new(31.5, "31.5"),
        new(63, "63"),
        new(125, "125"),
        new(250, "250"),
        new(500, "500"),
        new(1000, "1k"),
        new(2000, "2k"),
        new(4000, "4k"),
        new(8000, "8k"),
        new(16000, "16k"),
    ];

    /// <summary>Index of the band in <paramref name="bands"/> closest to <paramref name="frequencyHz"/> on a log scale.</summary>
    public static int NearestIndex(double frequencyHz, IReadOnlyList<OctaveBand> bands)
    {
        ArgumentNullException.ThrowIfNull(bands);
        if (bands.Count == 0)
        {
            throw new ArgumentException("At least one band is required.", nameof(bands));
        }

        var best = 0;
        var bestDistance = double.MaxValue;
        for (var i = 0; i < bands.Count; i++)
        {
            var distance = FrequencyMath.OctaveDistance(frequencyHz, bands[i].CenterHz);
            if (distance < bestDistance)
            {
                best = i;
                bestDistance = distance;
            }
        }

        return best;
    }
}
