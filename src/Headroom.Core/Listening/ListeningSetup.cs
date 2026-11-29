using System.Text.Json.Serialization;

namespace Headroom.Core.Listening;

/// <summary>What the user listens on (ADR-0008).</summary>
[JsonConverter(typeof(JsonStringEnumConverter<PlaybackDevice>))]
public enum PlaybackDevice
{
    [JsonStringEnumMemberName("headphones")] Headphones,
    [JsonStringEnumMemberName("monitors")] StudioMonitors,
    [JsonStringEnumMemberName("laptop")] LaptopSpeakers,
    [JsonStringEnumMemberName("phone")] PhoneSpeakers,
}

/// <summary>
/// Result of the first-run listening setup (ADR-0008): the playback device and the in-app
/// output level the user found comfortable with the reference noise.
/// </summary>
public sealed record ListeningSetup(PlaybackDevice Device, double OutputLevelDb, DateTimeOffset SetAt)
{
    public const string StorageKey = "listening-setup";
    public const double DefaultOutputLevelDb = -6;
    public const double MinOutputLevelDb = -30;
    public const double MaxOutputLevelDb = 0;

    /// <summary>
    /// Lowest frequency worth asking about on this device. Conservative starting values:
    /// small speakers reproduce little below these. To be tuned with real-world feedback.
    /// </summary>
    public double LowestUsableHz => Device switch
    {
        PlaybackDevice.LaptopSpeakers => 125,
        PlaybackDevice.PhoneSpeakers => 250,
        _ => 31.5,
    };

    public static string DeviceName(PlaybackDevice device) => device switch
    {
        PlaybackDevice.Headphones => "Headphones",
        PlaybackDevice.StudioMonitors => "Studio monitors",
        PlaybackDevice.LaptopSpeakers => "Laptop speakers",
        PlaybackDevice.PhoneSpeakers => "Phone speakers",
        _ => device.ToString(),
    };
}
