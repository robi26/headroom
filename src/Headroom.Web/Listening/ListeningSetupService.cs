using Headroom.Core.Listening;
using Headroom.Web.Storage;
using Microsoft.JSInterop;

namespace Headroom.Web.Listening;

/// <summary>Loads and saves the listening setup (ADR-0008) and tells components when it changes.</summary>
public sealed class ListeningSetupService(ISettingsStore store, TimeProvider time)
{
    private Task? _loading;

    public ListeningSetup? Current { get; private set; }

    public bool IsConfigured => Current is not null;

    /// <summary>True when the browser refused to store the setup; it then lasts for this visit only.</summary>
    public bool StoredForThisVisitOnly { get; private set; }

    public double OutputLevelDb => Current?.OutputLevelDb ?? ListeningSetup.DefaultOutputLevelDb;

    public event Action? Changed;

    public Task LoadAsync() => _loading ??= LoadCoreAsync();

    public async Task SaveAsync(PlaybackDevice device, double outputLevelDb)
    {
        var level = Math.Clamp(outputLevelDb, ListeningSetup.MinOutputLevelDb, ListeningSetup.MaxOutputLevelDb);
        Current = new ListeningSetup(device, Math.Round(level, 1), time.GetUtcNow());
        try
        {
            await store.SetAsync(ListeningSetup.StorageKey, Current);
            StoredForThisVisitOnly = false;
        }
        catch (JSException)
        {
            StoredForThisVisitOnly = true;
        }

        Changed?.Invoke();
    }

    private async Task LoadCoreAsync()
    {
        try
        {
            Current = await store.GetAsync<ListeningSetup>(ListeningSetup.StorageKey);
        }
        catch (JSException)
        {
            // Storage unavailable (private window, blocked site data): run without a saved setup.
            Current = null;
        }

        Changed?.Invoke();
    }
}
