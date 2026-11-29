using Microsoft.JSInterop;

namespace Headroom.Web.Storage;

/// <summary>IndexedDB settings through wwwroot/js/storage.js.</summary>
public sealed class JsSettingsStore(IJSRuntime js) : ISettingsStore, IAsyncDisposable
{
    private Task<IJSObjectReference>? _module;

    public async Task<T?> GetAsync<T>(string key) => await (await ModuleAsync()).InvokeAsync<T?>("getSetting", key);

    public async Task SetAsync<T>(string key, T value) => await (await ModuleAsync()).InvokeVoidAsync("setSetting", key, value);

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

    /// <summary>The import task is cached, so concurrent first calls share one import.</summary>
    private Task<IJSObjectReference> ModuleAsync()
    {
        if (_module is null || _module.IsFaulted || _module.IsCanceled)
        {
            _module = js.InvokeAsync<IJSObjectReference>("import", "./js/storage.js").AsTask();
        }

        return _module;
    }
}
