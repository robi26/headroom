using Headroom.Web.Platform;

namespace Headroom.Web.Tests.Fakes;

/// <summary>A browser whose update, install offer and storage the test decides.</summary>
public sealed class FakePlatform : IPlatform
{
    public bool UpdateReady { get; private set; }

    public bool CanInstall { get; private set; }

    public event Action? Changed;

    public StorageStatus Storage { get; set; } = new(true, false, 3_400_000, 2_000_000_000);

    /// <summary>What the browser answers when asked to keep the data.</summary>
    public bool GrantPersistence { get; set; } = true;

    /// <summary>What the user does in the install dialog.</summary>
    public bool AcceptInstall { get; set; } = true;

    public int UpdatesApplied { get; private set; }

    public int PersistRequests { get; private set; }

    public Task StartAsync() => Task.CompletedTask;

    public void OfferUpdate()
    {
        UpdateReady = true;
        Changed?.Invoke();
    }

    public void OfferInstall()
    {
        CanInstall = true;
        Changed?.Invoke();
    }

    public Task ApplyUpdateAsync()
    {
        UpdatesApplied++;
        return Task.CompletedTask;
    }

    public Task<bool> InstallAsync()
    {
        CanInstall = false;
        Changed?.Invoke();
        return Task.FromResult(AcceptInstall);
    }

    public Task<StorageStatus> GetStorageAsync() => Task.FromResult(Storage);

    public Task<bool> PersistAsync()
    {
        PersistRequests++;
        if (GrantPersistence)
        {
            Storage = Storage with { Persisted = true };
        }

        return Task.FromResult(GrantPersistence);
    }
}
