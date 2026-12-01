using Headroom.Core.Audio;
using Headroom.Web.Audio;
using Microsoft.JSInterop;

namespace Headroom.Web.Tests;

/// <summary>The C# wrapper around the JS module, against a fake JS runtime.</summary>
public class AudioEngineInteropTests
{
    [Fact]
    public async Task Concurrent_first_calls_share_one_JS_engine()
    {
        // Regression: a page command and a widget attaching while the import was still running
        // each created an engine, so the meter listened to a different engine than the one playing.
        var js = new SlowJsRuntime();
        var engine = new AudioEngine(js);

        var first = engine.SetOutputLevelAsync(-6).AsTask();
        var second = engine.SetSourceAsync(SourceSpec.PinkNoise).AsTask();
        js.ReleaseImport();
        await Task.WhenAll(first, second);

        Assert.Equal(1, js.Imports);
        Assert.Equal(1, js.Module.EnginesCreated);
        Assert.Equal(["setOutputLevel", "setSource"], js.Module.Engine.Calls.Order());
    }

    [Fact]
    public async Task A_failed_import_is_retried_on_the_next_call()
    {
        var js = new SlowJsRuntime { FailFirstImport = true };
        var engine = new AudioEngine(js);
        js.ReleaseImport();

        await Assert.ThrowsAsync<JSException>(() => engine.PlayAsync().AsTask());
        await engine.PlayAsync();

        Assert.Equal(2, js.Imports);
        Assert.Equal(["play"], js.Module.Engine.Calls);
    }

    private sealed class SlowJsRuntime : IJSRuntime
    {
        private readonly TaskCompletionSource _import = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public FakeModule Module { get; } = new();

        public int Imports { get; private set; }

        public bool FailFirstImport { get; set; }

        public void ReleaseImport() => _import.TrySetResult();

        public async ValueTask<TValue> InvokeAsync<TValue>(string identifier, object?[]? args)
        {
            Assert.Equal("import", identifier);
            Imports++;
            await _import.Task;
            if (FailFirstImport && Imports == 1)
            {
                throw new JSException("Failed to fetch dynamically imported module");
            }

            return (TValue)(object)Module;
        }

        public ValueTask<TValue> InvokeAsync<TValue>(string identifier, CancellationToken cancellationToken, object?[]? args) =>
            InvokeAsync<TValue>(identifier, args);
    }

    private sealed class FakeModule : IJSObjectReference
    {
        public FakeEngine Engine { get; } = new();

        public int EnginesCreated { get; private set; }

        public ValueTask<TValue> InvokeAsync<TValue>(string identifier, object?[]? args)
        {
            Assert.Equal("createEngine", identifier);
            EnginesCreated++;
            return ValueTask.FromResult((TValue)(object)Engine);
        }

        public ValueTask<TValue> InvokeAsync<TValue>(string identifier, CancellationToken cancellationToken, object?[]? args) =>
            InvokeAsync<TValue>(identifier, args);

        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }

    private sealed class FakeEngine : IJSObjectReference
    {
        public List<string> Calls { get; } = [];

        /// <summary>Concurrent callers resume on thread-pool threads (RunContinuationsAsynchronously), so recording needs a lock.</summary>
        public ValueTask<TValue> InvokeAsync<TValue>(string identifier, object?[]? args)
        {
            lock (Calls)
            {
                Calls.Add(identifier);
            }

            return ValueTask.FromResult(default(TValue)!);
        }

        public ValueTask<TValue> InvokeAsync<TValue>(string identifier, CancellationToken cancellationToken, object?[]? args) =>
            InvokeAsync<TValue>(identifier, args);

        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }
}
