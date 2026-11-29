using System.Text.Json;
using Headroom.Core.Listening;

namespace Headroom.Core.Tests;

public class ListeningSetupTests
{
    [Theory]
    [InlineData(PlaybackDevice.Headphones, 31.5)]
    [InlineData(PlaybackDevice.StudioMonitors, 31.5)]
    [InlineData(PlaybackDevice.LaptopSpeakers, 125)]
    [InlineData(PlaybackDevice.PhoneSpeakers, 250)]
    public void Small_speakers_skip_the_lowest_bands(PlaybackDevice device, double lowestHz) =>
        Assert.Equal(lowestHz, new ListeningSetup(device, -6, DateTimeOffset.UnixEpoch).LowestUsableHz);

    [Fact]
    public void Round_trips_through_json_as_stored_in_IndexedDB()
    {
        var setup = new ListeningSetup(PlaybackDevice.LaptopSpeakers, -12.5, new DateTimeOffset(2026, 11, 29, 12, 0, 0, TimeSpan.Zero));
        var web = new JsonSerializerOptions(JsonSerializerDefaults.Web);

        var json = JsonSerializer.Serialize(setup, web);

        Assert.Contains("\"device\":\"laptop\"", json, StringComparison.Ordinal);
        Assert.Equal(setup, JsonSerializer.Deserialize<ListeningSetup>(json, web));
    }
}
