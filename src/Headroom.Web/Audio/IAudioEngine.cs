using Headroom.Core.Audio;

namespace Headroom.Web.Audio;

/// <summary>
/// Narrow command interface to the TypeScript audio engine (ADR-0003).
/// C# sends high-level commands; samples and animation frames never cross interop.
/// </summary>
public interface IAudioEngine
{
    /// <summary>Creates or resumes the AudioContext. Call from a user gesture (browser autoplay policy).</summary>
    ValueTask StartAsync();

    ValueTask SetSourceAsync(SourceSpec source);

    /// <summary>Sets the processing chain of path B.</summary>
    ValueTask SetChainAsync(IReadOnlyList<ProcessorSpec> chain);

    /// <summary>Crossfades to path A (original) or B (processed).</summary>
    ValueTask SetMonitorAsync(MonitorPath path);

    ValueTask PlayAsync();

    ValueTask StopAsync();
}
