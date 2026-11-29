using System.Text.Json.Serialization;
using Headroom.Core.Audio;

namespace Headroom.Core.Experiments;

/// <summary>Which Explore tool a guided experiment runs in (ADR-0009).</summary>
[JsonConverter(typeof(JsonStringEnumConverter<ExperimentTool>))]
public enum ExperimentTool
{
    [JsonStringEnumMemberName("eq")] Eq,
    [JsonStringEnumMemberName("tone")] Tone,
}

/// <summary>A short guided exploration: a sequence of steps with optional presets (ADR-0009).</summary>
public sealed record Experiment(
    string Id,
    string Title,
    ExperimentTool Tool,
    int Minutes,
    string Summary,
    SourceKind Source,
    IReadOnlyList<ExperimentStep> Steps);

/// <summary>
/// One step. A step may set the EQ bands and monitor path (EQ tool) or the tone frequency
/// (tone tool) when it is entered; otherwise it keeps what the user has.
/// </summary>
public sealed record ExperimentStep(
    string Text,
    IReadOnlyList<ProcessorSpec>? Bands = null,
    MonitorPath? Monitor = null,
    double? FrequencyHz = null);
