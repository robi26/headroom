namespace Headroom.Core.Frequencies;

/// <summary>Frequency maths on a log scale (ADR-0007).</summary>
public static class FrequencyMath
{
    /// <summary>Distance between two frequencies in octaves: |log2(a / b)|.</summary>
    public static double OctaveDistance(double aHz, double bHz)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(aHz);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(bHz);
        return Math.Abs(Math.Log2(aHz / bHz));
    }

    /// <summary>Bandwidth in octaves of a peaking filter with quality factor <paramref name="q"/>.</summary>
    public static double BandwidthOctavesFromQ(double q)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(q);
        return 2 / Math.Log(2) * Math.Asinh(1 / (2 * q));
    }

    /// <summary>Quality factor of a peaking filter that is <paramref name="octaves"/> wide.</summary>
    public static double QFromBandwidthOctaves(double octaves)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(octaves);
        var ratio = Math.Pow(2, octaves);
        return Math.Sqrt(ratio) / (ratio - 1);
    }
}
