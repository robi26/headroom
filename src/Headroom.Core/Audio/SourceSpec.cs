using System.Text.Json.Serialization;

namespace Headroom.Core.Audio;

/// <summary>Kinds of audio source. Serialised names match the TypeScript engine.</summary>
[JsonConverter(typeof(JsonStringEnumConverter<SourceKind>))]
public enum SourceKind
{
    [JsonStringEnumMemberName("pink")] PinkNoise,
    [JsonStringEnumMemberName("sine")] Sine,
    [JsonStringEnumMemberName("clip")] Clip,
}

/// <summary>What the engine plays (ADR-0006).</summary>
/// <param name="Kind">Generated signal or clip.</param>
/// <param name="FrequencyHz">Frequency of a sine source.</param>
/// <param name="Url">Audio file to loop, for clip sources (relative to the app base).</param>
/// <param name="GainDb">Level correction for clips.</param>
public sealed record SourceSpec(
    SourceKind Kind,
    double FrequencyHz = 1000,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Url = null,
    double GainDb = 0)
{
    public static SourceSpec PinkNoise { get; } = new(SourceKind.PinkNoise);

    public static SourceSpec Sine(double frequencyHz) => new(SourceKind.Sine, frequencyHz);

    public static SourceSpec Clip(string url, double gainDb = 0) => new(SourceKind.Clip, Url: url, GainDb: gainDb);
}
