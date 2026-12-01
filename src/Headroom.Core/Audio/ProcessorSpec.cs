using System.Text.Json.Serialization;

namespace Headroom.Core.Audio;

/// <summary>Filter types the engine supports in v1. Serialised names match the TypeScript engine.</summary>
[JsonConverter(typeof(JsonStringEnumConverter<FilterKind>))]
public enum FilterKind
{
    [JsonStringEnumMemberName("peaking")] Peaking,
    [JsonStringEnumMemberName("lowshelf")] LowShelf,
    [JsonStringEnumMemberName("highshelf")] HighShelf,

    /// <summary>Console high-pass, 12 dB/octave (2nd-order Butterworth). Gain is not used; Q is 0.71.</summary>
    [JsonStringEnumMemberName("highpass")] HighPass,

    /// <summary>Console high-pass, 24 dB/octave (4th-order Butterworth, two stages). Gain and Q are not used.</summary>
    [JsonStringEnumMemberName("highpass24")] HighPass24,
}

/// <summary>One processor in a chain, described as data (ADR-0003).</summary>
/// <param name="Kind">Filter type.</param>
/// <param name="FrequencyHz">Centre (peaking) or corner (shelf) frequency.</param>
/// <param name="GainDb">Boost (positive) or cut (negative) in dB.</param>
/// <param name="Q">Quality factor; used by peaking filters and the 12 dB/octave high-pass.</param>
public sealed record ProcessorSpec(FilterKind Kind, double FrequencyHz, double GainDb, double Q = 1.41);

/// <summary>Console high-pass filters (ADR-0013).</summary>
public static class HighPass
{
    /// <summary>Butterworth Q: maximally flat, -3 dB at the corner.</summary>
    public const double ButterworthQ = 0.7071;

    /// <summary>Stage Qs of a 4th-order Butterworth high-pass (24 dB/octave), -3 dB at the corner.</summary>
    public static IReadOnlyList<double> Butterworth4Qs { get; } = [0.5412, 1.3066];

    public static ProcessorSpec Of(FilterKind kind, double cornerHz) => kind switch
    {
        FilterKind.HighPass or FilterKind.HighPass24 => new ProcessorSpec(kind, cornerHz, 0, ButterworthQ),
        _ => throw new ArgumentException($"{kind} is not a high-pass.", nameof(kind)),
    };

    public static bool IsHighPass(this FilterKind kind) => kind is FilterKind.HighPass or FilterKind.HighPass24;

    /// <summary>"12 dB/oct" or "24 dB/oct".</summary>
    public static string SlopeName(FilterKind kind) => kind == FilterKind.HighPass24 ? "24 dB/oct" : "12 dB/oct";
}

/// <summary>A feedback-like ring for the ring-out exercise (ADR-0013). Mirrors RingSpec in types.ts.</summary>
/// <param name="FrequencyHz">Where it rings.</param>
/// <param name="DelaySeconds">Seconds after the command before it starts.</param>
/// <param name="StartDb">Level when it starts, in dBFS.</param>
/// <param name="GrowDbPerSecond">How fast it grows.</param>
/// <param name="MaxDb">It stops growing here.</param>
public sealed record RingSpec(double FrequencyHz, double DelaySeconds, double StartDb, double GrowDbPerSecond, double MaxDb);
