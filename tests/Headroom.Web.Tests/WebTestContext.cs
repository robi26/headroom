using System.Globalization;
using Bunit;
using Headroom.Core.Listening;
using Headroom.Web.Audio;
using Headroom.Web.Experiments;
using Headroom.Web.Listening;
using Headroom.Web.Storage;
using Headroom.Web.Tests.Fakes;
using Headroom.Web.Training;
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
        Services.AddSingleton<IProgressStore>(Progress);
        Services.AddSingleton<TrainingService>();
        Services.AddSingleton<ITrackLibrary>(Tracks);
        Services.AddSingleton<Platform.IPlatform>(Platform);
        Services.AddLocalization(options => options.ResourcesPath = "Resources");
        Services.AddSingleton<Localization.LanguageService>();

        // Tests read English texts unless a test switches the language itself (ADR-0014).
        CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
        CultureInfo.CurrentUICulture = CultureInfo.InvariantCulture;

        // Keyboard shortcuts import their own module; its calls need no answers in tests.
        JSInterop.SetupModule("./js/shortcuts.js").Mode = JSRuntimeMode.Loose;
    }

    protected FakeAudioEngine Engine { get; } = new();

    protected FakeSettingsStore Store { get; } = new();

    protected FakeProgressStore Progress { get; } = new();

    protected FakeTrackLibrary Tracks { get; } = new();

    protected FakePlatform Platform { get; } = new();

    /// <summary>Stores a listening setup, as if the user had done the setup before.</summary>
    protected void GivenListeningSetup(PlaybackDevice device = PlaybackDevice.Headphones, double levelDb = -9)
    {
        var setup = new ListeningSetup(device, levelDb, DateTimeOffset.UnixEpoch);
        Store.SetAsync(ListeningSetup.StorageKey, setup).GetAwaiter().GetResult();
    }
}
