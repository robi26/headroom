using System.Text.Json.Serialization;

namespace Headroom.Core.Audio;

/// <summary>Kinds of audio source. Serialised names match the TypeScript engine.</summary>
[JsonConverter(typeof(JsonStringEnumConverter<SourceKind>))]
public enum SourceKind
{
    [JsonStringEnumMemberName("pink")] PinkNoise,
    [JsonStringEnumMemberName("sine")] Sine,
}

/// <summary>What the engine plays (ADR-0006). Bundled clips and user tracks come later.</summary>
public sealed record SourceSpec(SourceKind Kind, double FrequencyHz = 1000)
{
    public static SourceSpec PinkNoise { get; } = new(SourceKind.PinkNoise);

    public static SourceSpec Sine(double frequencyHz) => new(SourceKind.Sine, frequencyHz);
}
