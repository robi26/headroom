using Headroom.Core.Frequencies;

namespace Headroom.Core.Tests;

public class FrequencyMathTests
{
    [Theory]
    [InlineData(1000, 2000, 1)]
    [InlineData(2000, 1000, 1)]
    [InlineData(250, 1000, 2)]
    [InlineData(440, 440, 0)]
    public void OctaveDistance_is_symmetric_log2_ratio(double a, double b, double expected) =>
        Assert.Equal(expected, FrequencyMath.OctaveDistance(a, b), 10);

    [Fact]
    public void OctaveDistance_treats_100_Hz_differently_at_low_and_high_frequencies()
    {
        Assert.Equal(1, FrequencyMath.OctaveDistance(100, 200), 10);
        Assert.True(FrequencyMath.OctaveDistance(8000, 8100) < 0.02);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-5)]
    public void OctaveDistance_rejects_non_positive_frequencies(double hz) =>
        Assert.Throws<ArgumentOutOfRangeException>(() => FrequencyMath.OctaveDistance(hz, 1000));

    [Theory]
    [InlineData(1.0, 1.414)]
    [InlineData(2.0, 0.667)]
    [InlineData(1.0 / 3, 4.318)]
    [InlineData(1.0 / 6, 8.651)]
    public void QFromBandwidthOctaves_matches_known_values(double octaves, double expectedQ) =>
        Assert.Equal(expectedQ, FrequencyMath.QFromBandwidthOctaves(octaves), 3);

    [Theory]
    [InlineData(0.5)]
    [InlineData(1.41)]
    [InlineData(8)]
    public void Bandwidth_and_Q_round_trip(double q) =>
        Assert.Equal(q, FrequencyMath.QFromBandwidthOctaves(FrequencyMath.BandwidthOctavesFromQ(q)), 9);
}
