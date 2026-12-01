using System.Text.Json;
using Headroom.Core.Training;
using Headroom.Web.Storage;
using Microsoft.JSInterop;

namespace Headroom.Web.Tests.Fakes;

/// <summary>In-memory sessions and results; records go through JSON like the real IndexedDB interop.</summary>
public sealed class FakeProgressStore : IProgressStore
{
    private static readonly JsonSerializerOptions Web = new(JsonSerializerDefaults.Web);

    private readonly Dictionary<Guid, string> _sessions = [];
    private readonly List<string> _results = [];

    /// <summary>Simulates a browser that refuses storage.</summary>
    public bool Unavailable { get; set; }

    public IReadOnlyList<SessionRecord> Sessions => [.. _sessions.Values.Select(json => JsonSerializer.Deserialize<SessionRecord>(json, Web)!)];

    public IReadOnlyList<ResultRecord> Results => [.. _results.Select(json => JsonSerializer.Deserialize<ResultRecord>(json, Web)!)];

    public Task SaveSessionAsync(SessionRecord session)
    {
        ThrowIfUnavailable();
        _sessions[session.Id] = JsonSerializer.Serialize(session, Web);
        return Task.CompletedTask;
    }

    public Task AddResultAsync(ResultRecord result)
    {
        ThrowIfUnavailable();
        if (Results.Any(r => r.Id == result.Id))
        {
            throw new JSException("ConstraintError: results are append-only.");
        }

        _results.Add(JsonSerializer.Serialize(result, Web));
        return Task.CompletedTask;
    }

    public Task<IReadOnlyList<SessionRecord>> GetRecentSessionsAsync(int limit)
    {
        ThrowIfUnavailable();
        return Task.FromResult<IReadOnlyList<SessionRecord>>([.. Sessions.OrderByDescending(s => s.CreatedAt).Take(limit)]);
    }

    public Task<IReadOnlyList<ResultRecord>> GetResultsAsync(Guid sessionId)
    {
        ThrowIfUnavailable();
        return Task.FromResult<IReadOnlyList<ResultRecord>>([.. Results.Where(r => r.SessionId == sessionId).OrderBy(r => r.QuestionIndex)]);
    }

    private void ThrowIfUnavailable()
    {
        if (Unavailable)
        {
            throw new JSException("The operation is insecure.");
        }
    }
}
