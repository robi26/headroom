using System.Text.Json;
using Headroom.Core.Audio;

namespace Headroom.Core.Tests;

/// <summary>
/// Contract with src/audio-engine/src/types.ts. Blazor JS interop serialises with the web defaults.
/// </summary>
public class AudioSpecSerializationTests
{
    private static readonly JsonSerializerOptions Web = new(JsonSerializerDefaults.Web);

    [Fact]
    public void ProcessorSpec_serialises_to_engine_shape() =>
        Assert.Equal(
            """{"kind":"peaking","frequencyHz":1000,"gainDb":6,"q":1.41}""",
            JsonSerializer.Serialize(new ProcessorSpec(FilterKind.Peaking, 1000, 6, 1.41), Web));

    [Theory]
    [InlineData(FilterKind.LowShelf, "lowshelf")]
    [InlineData(FilterKind.HighShelf, "highshelf")]
    public void FilterKind_uses_Web_Audio_type_names(FilterKind kind, string expected) =>
        Assert.Equal($"\"{expected}\"", JsonSerializer.Serialize(kind, Web));

    [Fact]
    public void SourceSpec_serialises_to_engine_shape()
    {
        Assert.Equal("""{"kind":"pink","frequencyHz":1000,"gainDb":0}""", JsonSerializer.Serialize(SourceSpec.PinkNoise, Web));
        Assert.Equal("""{"kind":"sine","frequencyHz":440,"gainDb":0}""", JsonSerializer.Serialize(SourceSpec.Sine(440), Web));
        Assert.Equal(
            """{"kind":"clip","frequencyHz":1000,"url":"audio/drums.opus","gainDb":-3}""",
            JsonSerializer.Serialize(SourceSpec.Clip("audio/drums.opus", -3), Web));
    }

    [Fact]
    public void MonitorPath_serialises_lowercase() =>
        Assert.Equal("\"b\"", JsonSerializer.Serialize(MonitorPath.B, Web));
}
