using Headroom.Core.Training;
using Microsoft.JSInterop;

namespace Headroom.Web.Storage;

/// <summary>IndexedDB sessions and results through wwwroot/js/storage.js.</summary>
public sealed class JsProgressStore(IJSRuntime js) : IProgressStore, IAsyncDisposable
{
    private readonly JsModule _module = new(js, "./js/storage.js");

    public async Task SaveSessionAsync(SessionRecord session) =>
        await (await _module.GetAsync()).InvokeVoidAsync("putSession", session);

    public async Task AddResultAsync(ResultRecord result) =>
        await (await _module.GetAsync()).InvokeVoidAsync("addResult", result);

    public async Task AddCorrectionResultAsync(CorrectionResultRecord result) =>
        await (await _module.GetAsync()).InvokeVoidAsync("addResult", result);

    public async Task<IReadOnlyList<SessionRecord>> GetRecentSessionsAsync(int limit) =>
        await (await _module.GetAsync()).InvokeAsync<SessionRecord[]>("getRecentSessions", limit);

    public async Task<IReadOnlyList<ResultRecord>> GetResultsAsync(Guid sessionId) =>
        await (await _module.GetAsync()).InvokeAsync<ResultRecord[]>("getSessionResults", sessionId);

    public ValueTask DisposeAsync() => _module.DisposeAsync();
}
