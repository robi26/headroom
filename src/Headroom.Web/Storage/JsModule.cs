using Microsoft.JSInterop;

namespace Headroom.Web.Storage;

/// <summary>
/// A lazily imported JS module. The import task is cached, so concurrent first calls share one
/// import; a failed import is retried on the next call.
/// </summary>
internal sealed class JsModule(IJSRuntime js, string path) : IAsyncDisposable
{
    private Task<IJSObjectReference>? _module;

    public Task<IJSObjectReference> GetAsync()
    {
        if (_module is null || _module.IsFaulted || _module.IsCanceled)
        {
            _module = js.InvokeAsync<IJSObjectReference>("import", path).AsTask();
        }

        return _module;
    }

    public async ValueTask DisposeAsync()
    {
        try
        {
            if (_module is { IsCompletedSuccessfully: true })
            {
                await _module.Result.DisposeAsync();
            }
        }
        catch (JSDisconnectedException)
        {
            // The page is going away.
        }
    }
}
