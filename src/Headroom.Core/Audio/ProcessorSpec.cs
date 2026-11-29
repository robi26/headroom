using System.Text.Json.Serialization;

namespace Headroom.Core.Audio;

/// <summary>Filter types the engine supports in v1. Serialised names match the TypeScript engine.</summary>
[JsonConverter(typeof(JsonStringEnumConverter<FilterKind>))]
public enum FilterKind
{
    [JsonStringEnumMemberName("peaking")] Peaking,
    [JsonStringEnumMemberName("lowshelf")] LowShelf,
    [JsonStringEnumMemberName("highshelf")] HighShelf,
}

/// <summary>One processor in a chain, described as data (ADR-0003).</summary>
/// <param name="Kind">Filter type.</param>
/// <param name="FrequencyHz">Centre (peaking) or corner (shelf) frequency.</param>
/// <param name="GainDb">Boost (positive) or cut (negative) in dB.</param>
/// <param name="Q">Quality factor; only used by peaking filters.</param>
public sealed record ProcessorSpec(FilterKind Kind, double FrequencyHz, double GainDb, double Q = 1.41);
