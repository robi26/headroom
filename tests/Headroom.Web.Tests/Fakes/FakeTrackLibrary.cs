using Headroom.Web.Storage;
using Microsoft.AspNetCore.Components;

namespace Headroom.Web.Tests.Fakes;

/// <summary>In-memory tracks. <see cref="NextImport"/> decides what the next file pick gives.</summary>
public sealed class FakeTrackLibrary : ITrackLibrary
{
    public List<TrackInfo> Tracks { get; } = [];

    /// <summary>The track the next import returns, or the error it throws.</summary>
    public Func<TrackInfo>? NextImport { get; set; }

    public static TrackInfo Track(string name, double gainDb = -6) =>
        new(Guid.NewGuid(), name, "audio/mpeg", 4_000_000, 185, gainDb, DateTimeOffset.UnixEpoch, DateTimeOffset.UnixEpoch);

    public static string UrlOf(Guid id) => $"blob:{id}";

    /// <summary>When set, GetUrlAsync waits for it, like reading a large track from IndexedDB.</summary>
    public TaskCompletionSource? UrlGate { get; set; }

    public Task<TrackInfo> ImportAsync(ElementReference fileInput)
    {
        var track = (NextImport ?? throw new TrackImportException("No file was chosen."))();
        Tracks.Insert(0, track);
        return Task.FromResult(track);
    }

    /// <summary>When set, ListAsync waits for it, like a slow IndexedDB read.</summary>
    public TaskCompletionSource? ListGate { get; set; }

    public async Task<IReadOnlyList<TrackInfo>> ListAsync()
    {
        if (ListGate is not null)
        {
            await ListGate.Task;
        }

        return [.. Tracks];
    }

    public async Task<string?> GetUrlAsync(Guid id)
    {
        if (UrlGate is not null)
        {
            await UrlGate.Task;
        }

        return Tracks.Any(t => t.Id == id) ? UrlOf(id) : null;
    }

    public Task DeleteAsync(Guid id)
    {
        Tracks.RemoveAll(t => t.Id == id);
        return Task.CompletedTask;
    }
}
