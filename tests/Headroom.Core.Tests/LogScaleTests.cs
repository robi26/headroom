using Headroom.Core.Frequencies;

namespace Headroom.Core.Tests;

public class LogScaleTests
{
    [Fact]
    public void Maps_the_geometric_mean_to_the_middle()
    {
        var scale = LogScale.AudibleFrequencies;
        Assert.Equal(0, scale.ToUnit(20), 10);
        Assert.Equal(1, scale.ToUnit(20000), 10);
        Assert.Equal(0.5, scale.ToUnit(Math.Sqrt(20 * 20000)), 10);
    }

    [Theory]
    [InlineData(31.5)]
    [InlineData(1000)]
    [InlineData(15000)]
    public void Round_trips(double hz) =>
        Assert.Equal(hz, LogScale.AudibleFrequencies.FromUnit(LogScale.AudibleFrequencies.ToUnit(hz)), 6);

    [Fact]
    public void Clamps_outside_the_range()
    {
        Assert.Equal(0, LogScale.AudibleFrequencies.ToUnit(5));
        Assert.Equal(20000, LogScale.AudibleFrequencies.FromUnit(2), 6);
    }
}
