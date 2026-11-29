namespace Headroom.Core.Frequencies;

/// <summary>A frequency band identified by its nominal centre frequency.</summary>
/// <param name="CenterHz">Exact centre used for audio and maths.</param>
/// <param name="Label">Short label as shown to the user, e.g. "1k".</param>
public sealed record OctaveBand(double CenterHz, string Label);
