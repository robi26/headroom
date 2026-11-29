using Headroom.Core.Listening;
using Headroom.Web.Listening;
using Headroom.Web.Tests.Fakes;

namespace Headroom.Web.Tests;

public class ListeningSetupServiceTests
{
    [Fact]
    public async Task Without_browser_storage_it_runs_with_no_saved_setup()
    {
        var service = new ListeningSetupService(new FakeSettingsStore { Unavailable = true }, TimeProvider.System);

        await service.LoadAsync();

        Assert.False(service.IsConfigured);
        Assert.Equal(ListeningSetup.DefaultOutputLevelDb, service.OutputLevelDb);
    }

    [Fact]
    public async Task Without_browser_storage_a_setup_lasts_for_this_visit()
    {
        var service = new ListeningSetupService(new FakeSettingsStore { Unavailable = true }, TimeProvider.System);
        var changes = 0;
        service.Changed += () => changes++;

        await service.SaveAsync(PlaybackDevice.Headphones, -8);

        Assert.True(service.IsConfigured);
        Assert.True(service.StoredForThisVisitOnly);
        Assert.Equal(1, changes);
    }

    [Fact]
    public async Task Clamps_the_level_to_the_allowed_range()
    {
        var service = new ListeningSetupService(new FakeSettingsStore(), TimeProvider.System);

        await service.SaveAsync(PlaybackDevice.Headphones, 12);

        Assert.Equal(ListeningSetup.MaxOutputLevelDb, service.OutputLevelDb);
    }

    [Fact]
    public async Task Loads_once()
    {
        var store = new FakeSettingsStore();
        await store.SetAsync(ListeningSetup.StorageKey, new ListeningSetup(PlaybackDevice.PhoneSpeakers, -20, DateTimeOffset.UnixEpoch));
        var service = new ListeningSetupService(store, TimeProvider.System);

        await Task.WhenAll(service.LoadAsync(), service.LoadAsync());

        Assert.Equal(PlaybackDevice.PhoneSpeakers, service.Current?.Device);
    }
}
