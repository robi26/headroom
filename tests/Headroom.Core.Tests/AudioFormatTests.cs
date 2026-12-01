using Headroom.Core.Formatting;

namespace Headroom.Core.Tests;

/// <summary>Same expectations as src/audio-engine/src/scales.test.ts, so both sides read alike.</summary>
public class AudioFormatTests
{
    [Theory]
    [InlineData(31.5, "31.5 Hz")]
    [InlineData(80, "80 Hz")]
    [InlineData(250, "250 Hz")]
    [InlineData(1200, "1.2 kHz")]
    [InlineData(1250, "1.25 kHz")]
    [InlineData(12500, "12.5 kHz")]
    public void Hz(double hz, string expected) => Assert.Equal(expected, AudioFormat.Hz(hz));

    [Theory]
    [InlineData(6, "+6.0 dB")]
    [InlineData(-3.25, "−3.3 dB")]
    [InlineData(0, "0.0 dB")]
    [InlineData(-0.02, "0.0 dB")]
    public void Db(double db, string expected) => Assert.Equal(expected, AudioFormat.Db(db));

    [Theory]
    [InlineData(1, "1 oct")]
    [InlineData(2.04, "2 oct")]
    [InlineData(0.18, "0.18 oct")]
    public void Octaves(double octaves, string expected) => Assert.Equal(expected, AudioFormat.Octaves(octaves));

    [Theory]
    [InlineData(17.15, "17.15 m")]
    [InlineData(0.343, "34 cm")]
    [InlineData(0.0172, "1.7 cm")]
    public void Length(double metres, string expected) => Assert.Equal(expected, AudioFormat.Length(metres));

    [Theory]
    [InlineData(1.0 / 12, "1/12 oct")]
    [InlineData(-1.0 / 6, "1/6 oct")]
    [InlineData(0.25, "1/4 oct")]
    [InlineData(0.34, "1/3 oct")]
    [InlineData(0.5, "1/2 oct")]
    [InlineData(5.0 / 6, "5/6 oct")]
    [InlineData(1.3, "1.3 oct")]
    [InlineData(0.01, "0 oct")]
    public void Octave_fractions_are_reduced_twelfths(double octaves, string expected)
    {
        Assert.Equal(expected, Headroom.Core.Formatting.AudioFormat.OctaveFraction(octaves));
    }
}
