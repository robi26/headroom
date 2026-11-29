using Headroom.Core.Frequencies;

namespace Headroom.Core.Tests;

public class OctaveBandsTests
{
    [Fact]
    public void Iso_has_ten_bands_from_31_5_Hz_to_16_kHz()
    {
        Assert.Equal(10, OctaveBands.Iso.Count);
        Assert.Equal(31.5, OctaveBands.Iso[0].CenterHz);
        Assert.Equal(16000, OctaveBands.Iso[^1].CenterHz);
    }

    [Theory]
    [InlineData(1000, "1k")]
    [InlineData(1300, "1k")]
    [InlineData(1500, "2k")]
    [InlineData(40, "31.5")]
    [InlineData(20000, "16k")]
    public void NearestIndex_uses_log_distance(double hz, string expectedLabel) =>
        Assert.Equal(expectedLabel, OctaveBands.Iso[OctaveBands.NearestIndex(hz, OctaveBands.Iso)].Label);
}
