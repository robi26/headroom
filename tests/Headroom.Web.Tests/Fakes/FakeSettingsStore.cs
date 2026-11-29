using System.Text.Json;
using Headroom.Web.Storage;
using Microsoft.JSInterop;

namespace Headroom.Web.Tests.Fakes;

/// <summary>In-memory settings; values go through JSON like the real IndexedDB interop.</summary>
public sealed class FakeSettingsStore : ISettingsStore
{
    private static readonly JsonSerializerOptions Web = new(JsonSerializerDefaults.Web);

    public Dictionary<string, string> Values { get; } = [];

    /// <summary>Simulates a browser that refuses storage (private window, blocked site data).</summary>
    public bool Unavailable { get; set; }

    public Task<T?> GetAsync<T>(string key)
    {
        ThrowIfUnavailable();
        return Task.FromResult(Values.TryGetValue(key, out var json) ? JsonSerializer.Deserialize<T>(json, Web) : default);
    }

    public Task SetAsync<T>(string key, T value)
    {
        ThrowIfUnavailable();
        Values[key] = JsonSerializer.Serialize(value, Web);
        return Task.CompletedTask;
    }

    private void ThrowIfUnavailable()
    {
        if (Unavailable)
        {
            throw new JSException("The operation is insecure.");
        }
    }
}
