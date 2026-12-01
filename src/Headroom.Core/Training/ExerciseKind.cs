using System.Text.Json.Serialization;

namespace Headroom.Core.Training;

/// <summary>Exercise types of Train mode (ADR-0007). The serialised name is also the URL slug.</summary>
[JsonConverter(typeof(JsonStringEnumConverter<ExerciseKind>))]
public enum ExerciseKind
{
    /// <summary>Hear a sine tone, name its band.</summary>
    [JsonStringEnumMemberName("frequency")] FrequencyRecognition,

    /// <summary>One band is boosted or cut on pink noise; name the band (and the direction).</summary>
    [JsonStringEnumMemberName("eq-band")] EqBandId,

    /// <summary>A hidden EQ changes the sound; set an EQ that undoes it.</summary>
    [JsonStringEnumMemberName("eq-correction")] EqCorrection,

    /// <summary>A feedback-like ring builds up; pull it with a notch, fast (FOH, ADR-0013).</summary>
    [JsonStringEnumMemberName("ring-out")] RingOut,

    /// <summary>Set a console high-pass to match a hidden one (FOH, ADR-0013).</summary>
    [JsonStringEnumMemberName("high-pass")] HighPass,
}

/// <summary>Whether an EQ band was boosted or cut.</summary>
[JsonConverter(typeof(JsonStringEnumConverter<GainDirection>))]
public enum GainDirection
{
    [JsonStringEnumMemberName("boost")] Boost,
    [JsonStringEnumMemberName("cut")] Cut,
}
