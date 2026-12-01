using Microsoft.JSInterop;

namespace Headroom.Web.Storage;

/// <summary>IndexedDB settings through wwwroot/js/storage.js.</summary>
public sealed class JsSettingsStore(IJSRuntime js) : ISettingsStore, IAsyncDisposable
{
    private readonly JsModule _module = new(js, "./js/storage.js");

    public async Task<T?> GetAsync<T>(string key) => await (await _module.GetAsync()).InvokeAsync<T?>("getSetting", key);

    public async Task SetAsync<T>(string key, T value) => await (await _module.GetAsync()).InvokeVoidAsync("setSetting", key, value);

    public ValueTask DisposeAsync() => _module.DisposeAsync();
}
