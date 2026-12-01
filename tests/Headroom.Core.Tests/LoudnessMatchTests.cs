using Headroom.Core.Audio;

namespace Headroom.Core.Tests;

public class LoudnessMatchTests
{
    private static ProcessorSpec Bell(double hz, double gainDb, double q = 1.41) => new(FilterKind.Peaking, hz, gainDb, q);

    [Fact]
    public void An_empty_chain_needs_no_correction()
    {
        Assert.Equal(0, LoudnessMatch.PinkNoiseGainDb([]));
        Assert.Equal(0, LoudnessMatch.PinkNoiseGainDb([Bell(1000, 0)]), 9);
    }

    [Fact]
    public void A_boost_is_turned_down_and_a_cut_turned_up()
    {
        var boost = LoudnessMatch.PinkNoiseGainDb([Bell(1000, 12)]);
        var cut = LoudnessMatch.PinkNoiseGainDb([Bell(1000, -12)]);

        Assert.InRange(boost, -6, -1);
        Assert.InRange(cut, 0.3, 4);
    }

    [Fact]
    public void K_weighting_makes_a_presence_boost_count_more_than_a_bass_boost()
    {
        // BS.1770's high-frequency shelf weights 2-4 kHz up and its high-pass weights the deep bass down.
        var bass = LoudnessMatch.PinkNoiseGainDb([Bell(63, 12)]);
        var presence = LoudnessMatch.PinkNoiseGainDb([Bell(4000, 12)]);

        Assert.True(presence < bass, $"presence {presence} dB vs bass {bass} dB");
    }

    [Fact]
    public void Corrections_add_up_like_power()
    {
        var one = LoudnessMatch.PinkNoiseGainDb([Bell(1000, 6, 4)]);
        var two = LoudnessMatch.PinkNoiseGainDb([Bell(1000, 6, 4), Bell(4000, 6, 4)]);

        Assert.True(two < one);
    }

    [Theory]
    [InlineData(FilterKind.Peaking, 1000, 6, 1000, 6.0)]
    [InlineData(FilterKind.Peaking, 1000, -9, 1000, -9.0)]
    [InlineData(FilterKind.LowShelf, 200, 6, 20, 6.0)]
    [InlineData(FilterKind.LowShelf, 200, 6, 200, 3.0)]
    [InlineData(FilterKind.HighShelf, 4000, -6, 4000, -3.0)]
    [InlineData(FilterKind.HighShelf, 4000, -6, 20000, -6.0)]
    public void Biquads_follow_the_cookbook(FilterKind kind, double hz, double gainDb, double atHz, double expectedDb)
    {
        var biquad = Biquad.From(new ProcessorSpec(kind, hz, gainDb), 48000);

        Assert.Equal(expectedDb, biquad.MagnitudeDb(atHz, 48000), 0.2);
    }
}
