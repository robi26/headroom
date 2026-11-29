using Headroom.Core.Audio;
using Headroom.Core.Eq;

namespace Headroom.Core.Tests;

public class EqBandsTests
{
    private static ProcessorSpec Bell(double hz) => new(FilterKind.Peaking, hz, 0, EqLimits.DefaultQ);

    [Fact]
    public void Default_has_four_flat_bands_within_the_limits()
    {
        Assert.Equal(4, EqBands.Default.Count);
        Assert.All(EqBands.Default, b => Assert.Equal(0, b.GainDb));
        Assert.All(EqBands.Default, b => Assert.Equal(b, EqBands.Clamp(b)));
    }

    [Fact]
    public void Add_puts_a_flat_bell_in_the_largest_log_gap_and_keeps_frequency_order()
    {
        IReadOnlyList<ProcessorSpec> bands = [Bell(100), Bell(10000)];

        var (result, index) = EqBands.Add(bands);

        Assert.Equal(1, index);
        Assert.Equal(1000, result[1].FrequencyHz, 0);
        Assert.Equal(0, result[1].GainDb);
        Assert.Equal(FilterKind.Peaking, result[1].Kind);
        Assert.Equal(2, bands.Count);
    }

    [Fact]
    public void Add_into_the_low_gap_when_it_is_the_largest()
    {
        IReadOnlyList<ProcessorSpec> bands = [Bell(2000), Bell(4000), Bell(8000)];

        var (result, index) = EqBands.Add(bands);

        Assert.Equal(0, index);
        Assert.InRange(result[0].FrequencyHz, 150, 250);
    }

    [Fact]
    public void Bands_are_limited_to_one_to_five()
    {
        IReadOnlyList<ProcessorSpec> bands = [Bell(100)];
        Assert.False(EqBands.CanRemove(bands));
        Assert.Throws<InvalidOperationException>(() => EqBands.Remove(bands, 0));

        while (EqBands.CanAdd(bands))
        {
            bands = EqBands.Add(bands).Bands;
        }

        Assert.Equal(EqLimits.MaxBands, bands.Count);
        Assert.Throws<InvalidOperationException>(() => EqBands.Add(bands));
    }

    [Fact]
    public void Replace_clamps_to_the_limits()
    {
        var result = EqBands.Replace([Bell(1000)], 0, new ProcessorSpec(FilterKind.Peaking, 5, 40, 99));

        Assert.Equal(new ProcessorSpec(FilterKind.Peaking, 20, 18, 12), result[0]);
    }

    [Theory]
    [InlineData(63.27, 63.3)]
    [InlineData(437.6, 438)]
    [InlineData(4234, 4230)]
    public void RoundFrequency_matches_the_plot(double hz, double expected) =>
        Assert.Equal(expected, EqBands.RoundFrequency(hz), 6);
}
