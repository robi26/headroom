using Microsoft.AspNetCore.Components;

namespace Headroom.Web.Storage;

/// <summary>A user's own track (ADR-0006). The audio stays in IndexedDB; .NET only sees this description.</summary>
/// <param name="GainDb">Level correction to the pink-noise reference (ADR-0008).</param>
public sealed record TrackInfo(
    Guid Id,
    string Name,
    string Type,
    long Size,
    double DurationSeconds,
    double GainDb,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt);

/// <summary>Thrown when a chosen file can't be used as a track.</summary>
/// <param name="code">Why: "no-file", "too-large", "undecodable", "silent", or "other"; the page turns it into text (Tracks.Error.*).</param>
/// <param name="detail">The file name, the size limit in MB, or the browser's message for "other".</param>
public sealed class TrackImportException(string code, string detail, Exception? inner = null)
    : Exception($"Track import failed: {code} {detail}", inner)
{
    public string Code { get; } = code;

    public string Detail { get; } = detail;
}

/// <summary>The user's own tracks, kept in the browser and never uploaded (ADR-0004, ADR-0006).</summary>
public interface ITrackLibrary
{
    /// <summary>Imports the file chosen in <paramref name="fileInput"/>, an &lt;input type="file"&gt;.</summary>
    /// <exception cref="TrackImportException">The file is missing, too large, silent or can't be decoded.</exception>
    Task<TrackInfo> ImportAsync(ElementReference fileInput);

    /// <summary>All tracks, newest first.</summary>
    Task<IReadOnlyList<TrackInfo>> ListAsync();

    /// <summary>A URL the audio engine can load the track from, or null when it is gone.</summary>
    Task<string?> GetUrlAsync(Guid id);

    Task DeleteAsync(Guid id);
}
