namespace Headroom.Web.Storage;

/// <summary>Key/value settings kept in the browser (ADR-0004).</summary>
public interface ISettingsStore
{
    /// <summary>The stored value, or default when there is none.</summary>
    Task<T?> GetAsync<T>(string key);

    Task SetAsync<T>(string key, T value);
}
