using Headroom.Web.Audio;
using Headroom.Web.Listening;
using Microsoft.AspNetCore.Components;
using Microsoft.JSInterop;

namespace Headroom.Web.Components;

/// <summary>
/// Base for pages that play audio. It
/// <list type="bullet">
/// <item>configures the shared engine for this page when the page opens (source, chain, monitor, level),</item>
/// <item>runs engine commands one after another, in click order,</item>
/// <item>starts the engine on the first Play (a user gesture, for the browser's autoplay policy),</item>
/// <item>stops playback when the page goes away; the engine itself is shared and stays alive.</item>
/// </list>
/// </summary>
public abstract class AudioPageBase : ComponentBase, IAsyncDisposable
{
    private const ConfigureAwaitOptions ContinueHereSuppressingErrors =
        ConfigureAwaitOptions.ContinueOnCapturedContext | ConfigureAwaitOptions.SuppressThrowing;

    private Task _pending = Task.CompletedTask;
    private bool _disposed;

    [Inject] protected IAudioEngine Engine { get; set; } = default!;

    [Inject] protected ListeningSetupService Listening { get; set; } = default!;

    protected bool Started { get; private set; }

    protected bool Playing { get; private set; }

    /// <summary>True once this page has configured the engine; Play stays disabled until then.</summary>
    protected bool Ready { get; private set; }

    /// <summary>Last error from the engine, shown by pages; null when all is well.</summary>
    protected string? EngineError { get; private set; }

    /// <summary>Sets source, chain and monitor for this page. Runs when the page opens; no user gesture needed.</summary>
    protected abstract Task ConfigureEngineAsync();

    protected override async Task OnInitializedAsync()
    {
        await Listening.LoadAsync();
        await RunAsync(async () =>
        {
            await Engine.SetOutputLevelAsync(Listening.OutputLevelDb);
            // The engine is shared: level matching from an exercise must not carry over to other pages.
            await Engine.SetLevelMatchAsync(0);
            await ConfigureEngineAsync();
            Ready = true;
        });
    }

    /// <summary>Runs an engine command after the previous ones; JS errors end up in <see cref="EngineError"/>.</summary>
    protected Task RunAsync(Func<Task> action)
    {
        if (_disposed)
        {
            return Task.CompletedTask;
        }

        _pending = RunAfterAsync(_pending, action);
        return _pending;
    }

    /// <summary>Play or Stop, decided when the command runs, so rapid clicks keep their order.</summary>
    protected Task TogglePlayAsync() => RunAsync(() => Playing ? StopCoreAsync() : PlayCoreAsync());

    protected Task PlayAsync() => RunAsync(PlayCoreAsync);

    protected Task StopAsync() => RunAsync(StopCoreAsync);

    /// <summary>Stops playback from inside a command already running through <see cref="RunAsync"/> (queuing it would wait for itself).</summary>
    protected Task StopNowAsync() => StopCoreAsync();

    /// <summary>Starts playback from inside a command already running through <see cref="RunAsync"/>.</summary>
    protected Task PlayNowAsync() => PlayCoreAsync();

    private async Task PlayCoreAsync()
    {
        if (Playing)
        {
            return;
        }

        if (!Started)
        {
            await Engine.StartAsync();
            Started = true;
        }

        await Engine.PlayAsync();
        Playing = true;
    }

    private async Task StopCoreAsync()
    {
        if (!Playing)
        {
            return;
        }

        await Engine.StopAsync();
        Playing = false;
    }

    /// <summary>
    /// Stops playback when the page goes away (otherwise audio would keep running with no Stop button).
    /// A command still in flight, such as Play, is awaited first, so it cannot start audio after the Stop.
    /// </summary>
    public async ValueTask DisposeAsync()
    {
        GC.SuppressFinalize(this);
        _disposed = true;
        await _pending.ConfigureAwait(ContinueHereSuppressingErrors);
        await DisposePageAsync();

        if (!Playing)
        {
            return;
        }

        Playing = false;
        try
        {
            await Engine.StopAsync();
        }
        catch (JSDisconnectedException)
        {
            // The browser tab is closing; the audio stops with it.
        }
        catch (JSException)
        {
            // Nothing useful to show on a page that is being removed.
        }
    }

    /// <summary>Page-specific cleanup before playback is stopped.</summary>
    protected virtual ValueTask DisposePageAsync() => ValueTask.CompletedTask;

    private async Task RunAfterAsync(Task previous, Func<Task> action)
    {
        await previous.ConfigureAwait(ContinueHereSuppressingErrors);
        try
        {
            await action();
            EngineError = null;
        }
        catch (JSException ex)
        {
            EngineError = ex.Message;
        }
    }
}
