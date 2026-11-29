using System.Text.Json.Serialization;

namespace Headroom.Core.Audio;

/// <summary>Which of the two parallel paths is audible (ADR-0003).</summary>
[JsonConverter(typeof(JsonStringEnumConverter<MonitorPath>))]
public enum MonitorPath
{
    /// <summary>Reference, no processing.</summary>
    [JsonStringEnumMemberName("a")] A,

    /// <summary>Processed by the chain.</summary>
    [JsonStringEnumMemberName("b")] B,
}
