using Headroom.Web.Storage;
using Microsoft.JSInterop;

namespace Headroom.Web.Platform;

/// <summary>Whether the browser keeps the data when space runs low, and how much there is.</summary>
/// <param name="Supported">False where the browser has no Storage API; then nothing can be asked.</param>
public sealed record StorageStatus(bool Supported, bool Persisted, long UsageBytes, long QuotaBytes);

/// <summary>The app as installed in the browser (M4): updates, installing, and keeping the data.</summary>
public interface IPlatform
{
    /// <summary>A new version is installed and waits for a reload.</summary>
    bool UpdateReady { get; }

    /// <summary>The browser offers installing the app (Chromium-based browsers only).</summary>
    bool CanInstall { get; }

    /// <summary>Raised when <see cref="UpdateReady"/> or <see cref="CanInstall"/> changes.</summary>
    event Action? Changed;

    /// <summary>Starts listening; called once by the layout.</summary>
    Task StartAsync();

    /// <summary>Lets the new version take over and reloads the page.</summary>
    Task ApplyUpdateAsync();

    /// <summary>Shows the browser's install dialog; true when the user installed the app.</summary>
    Task<bool> InstallAsync();

    Task<StorageStatus> GetStorageAsync();

    /// <summary>Asks the browser to keep the data (ADR-0004); true when it now does.</summary>
    Task<bool> PersistAsync();
}

/// <summary><see cref="IPlatform"/> through wwwroot/js/pwa.js and storage.js.</summary>
public sealed class JsPlatform(IJSRuntime js) : IPlatform, IAsyncDisposable
{
    private readonly JsModule _pwa = new(js, "./js/pwa.js");
    private readonly JsModule _storage = new(js, "./js/storage.js");
    private DotNetObjectReference<JsPlatform>? _self;

    public bool UpdateReady { get; private set; }

    public bool CanInstall { get; private set; }

    public event Action? Changed;

    public async Task StartAsync()
    {
        if (_self is not null)
        {
            return;
        }

        _self = DotNetObjectReference.Create(this);
        try
        {
            await (await _pwa.GetAsync()).InvokeVoidAsync("watch", _self);
        }
        catch (JSException)
        {
            // No service worker (e.g. a private window): the app runs, it just can't update or install.
        }
    }

    [JSInvokable]
    public void OnUpdateReady()
    {
        UpdateReady = true;
        Changed?.Invoke();
    }

    [JSInvokable]
    public void OnInstallChanged(bool canInstall)
    {
        CanInstall = canInstall;
        Changed?.Invoke();
    }

    public async Task ApplyUpdateAsync() => await (await _pwa.GetAsync()).InvokeVoidAsync("applyUpdate");

    public async Task<bool> InstallAsync()
    {
        var installed = await (await _pwa.GetAsync()).InvokeAsync<bool>("install");
        CanInstall = false;
        Changed?.Invoke();
        return installed;
    }

    public async Task<StorageStatus> GetStorageAsync() =>
        await (await _storage.GetAsync()).InvokeAsync<StorageStatus>("storageStatus");

    public async Task<bool> PersistAsync() =>
        await (await _storage.GetAsync()).InvokeAsync<bool>("requestPersistence");

    public async ValueTask DisposeAsync()
    {
        _self?.Dispose();
        await _pwa.DisposeAsync();
        await _storage.DisposeAsync();
    }
}
