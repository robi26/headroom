using System.Text.Json;
using Headroom.Core.Progress;
using Headroom.Core.Training;
using Microsoft.JSInterop;

namespace Headroom.Web.Storage;

/// <summary>IndexedDB sessions and results through wwwroot/js/storage.js.</summary>
public sealed class JsProgressStore(IJSRuntime js) : IProgressStore, IAsyncDisposable
{
    private readonly JsModule _module = new(js, "./js/storage.js");

    public async Task SaveSessionAsync(SessionRecord session) =>
        await (await _module.GetAsync()).InvokeVoidAsync("putSession", session);

    /// <summary>Passed as object, so the record is serialised with all fields of its actual type.</summary>
    public async Task AddResultAsync(IAnswerRecord result) =>
        await (await _module.GetAsync()).InvokeVoidAsync("addResult", (object)result);

    public async Task<IReadOnlyList<SessionRecord>> GetRecentSessionsAsync(int limit) =>
        await (await _module.GetAsync()).InvokeAsync<SessionRecord[]>("getRecentSessions", limit);

    public async Task<IReadOnlyList<ResultRecord>> GetResultsAsync(Guid sessionId) =>
        await (await _module.GetAsync()).InvokeAsync<ResultRecord[]>("getSessionResults", sessionId);

    /// <summary>Answers come back as JSON, so each is read as the record type its kind names.</summary>
    public async Task<ProgressData> GetAllAsync()
    {
        var module = await _module.GetAsync();
        var sessions = await module.InvokeAsync<SessionRecord[]>("getAllSessions");
        var answers = await module.InvokeAsync<JsonElement[]>("getAllResults");
        return new ProgressData(sessions, AnswerRecords.Parse(answers));
    }

    public ValueTask DisposeAsync() => _module.DisposeAsync();
}
