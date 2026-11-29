using Bunit;
using Headroom.Core.Listening;
using Headroom.Web.Audio;
using Headroom.Web.Experiments;
using Headroom.Web.Listening;
using Headroom.Web.Storage;
using Headroom.Web.Tests.Fakes;
using Microsoft.Extensions.DependencyInjection;

namespace Headroom.Web.Tests;

/// <summary>bUnit context with the app's services, backed by fakes.</summary>
public abstract class WebTestContext : BunitContext
{
    protected WebTestContext()
    {
        Services.AddSingleton<IAudioEngine>(Engine);
        Services.AddSingleton<ISettingsStore>(Store);
        Services.AddSingleton(TimeProvider.System);
        Services.AddSingleton<ListeningSetupService>();
        Services.AddSingleton<IExperimentCatalog, FileExperimentCatalog>();
    }

    protected FakeAudioEngine Engine { get; } = new();

    protected FakeSettingsStore Store { get; } = new();

    /// <summary>Stores a listening setup, as if the user had done the setup before.</summary>
    protected void GivenListeningSetup(PlaybackDevice device = PlaybackDevice.Headphones, double levelDb = -9)
    {
        var setup = new ListeningSetup(device, levelDb, DateTimeOffset.UnixEpoch);
        Store.SetAsync(ListeningSetup.StorageKey, setup).GetAwaiter().GetResult();
    }
}
