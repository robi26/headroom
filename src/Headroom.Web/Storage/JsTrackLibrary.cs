using Microsoft.AspNetCore.Components;
using Microsoft.JSInterop;

namespace Headroom.Web.Storage;

/// <summary>Tracks in IndexedDB through wwwroot/js/storage.js.</summary>
public sealed class JsTrackLibrary(IJSRuntime js) : ITrackLibrary, IAsyncDisposable
{
    private readonly JsModule _module = new(js, "./js/storage.js");

    public async Task<TrackInfo> ImportAsync(ElementReference fileInput)
    {
        try
        {
            return await (await _module.GetAsync()).InvokeAsync<TrackInfo>("importTrack", fileInput, Guid.NewGuid());
        }
        catch (JSException ex)
        {
            throw Parse(FirstLine(ex.Message), ex);
        }
    }

    public async Task<IReadOnlyList<TrackInfo>> ListAsync() =>
        await (await _module.GetAsync()).InvokeAsync<TrackInfo[]>("listTracks");

    public async Task<string?> GetUrlAsync(Guid id) =>
        await (await _module.GetAsync()).InvokeAsync<string?>("getTrackUrl", id);

    public async Task DeleteAsync(Guid id) =>
        await (await _module.GetAsync()).InvokeVoidAsync("deleteTrack", id);

    public ValueTask DisposeAsync() => _module.DisposeAsync();

    /// <summary>"headroom:too-large:200" from storage.js, or any other browser error.</summary>
    internal static TrackImportException Parse(string message, Exception? inner = null)
    {
        var parts = message.Split(':', 3);
        return parts is ["headroom", var code, var detail]
            ? new TrackImportException(code, detail, inner)
            : new TrackImportException("other", message, inner);
    }

    /// <summary>JS errors arrive with their stack trace; the user only needs the message.</summary>
    private static string FirstLine(string message)
    {
        var line = message.Split('\n', 2)[0].Trim();
        return line.StartsWith("Error: ", StringComparison.Ordinal) ? line["Error: ".Length..] : line;
    }
}
