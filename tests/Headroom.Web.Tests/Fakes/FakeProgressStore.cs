using System.Text.Json;
using Headroom.Core.Progress;
using Headroom.Core.Training;
using Headroom.Web.Storage;
using Microsoft.JSInterop;

namespace Headroom.Web.Tests.Fakes;

/// <summary>In-memory sessions and results; records go through JSON like the real IndexedDB interop.</summary>
public sealed class FakeProgressStore : IProgressStore
{
    private static readonly JsonSerializerOptions Web = new(JsonSerializerDefaults.Web);

    private readonly Dictionary<Guid, string> _sessions = [];
    /// <summary>Every added answer as JSON of its actual type, like the real store.</summary>
    private readonly List<(Type Type, string Json)> _results = [];

    /// <summary>When set, adding a result waits for it, simulating a slow IndexedDB write.</summary>
    public TaskCompletionSource? SaveGate { get; set; }

    /// <summary>Simulates a browser that refuses storage.</summary>
    public bool Unavailable { get; set; }

    public IReadOnlyList<SessionRecord> Sessions => [.. _sessions.Values.Select(json => JsonSerializer.Deserialize<SessionRecord>(json, Web)!)];

    public IReadOnlyList<CorrectionResultRecord> CorrectionResults => Of<CorrectionResultRecord>();

    public IReadOnlyList<RingOutResultRecord> RingOutResults => Of<RingOutResultRecord>();

    public IReadOnlyList<HighPassResultRecord> HighPassResults => Of<HighPassResultRecord>();

    public IReadOnlyList<ResultRecord> Results => Of<ResultRecord>();

    public Task SaveSessionAsync(SessionRecord session)
    {
        ThrowIfUnavailable();
        _sessions[session.Id] = JsonSerializer.Serialize(session, Web);
        return Task.CompletedTask;
    }

    public async Task AddResultAsync(IAnswerRecord result)
    {
        if (SaveGate is not null)
        {
            await SaveGate.Task;
        }

        ThrowIfUnavailable();
        if (_results.Any(r => JsonSerializer.Deserialize<IdOnly>(r.Json, Web)!.Id == result.Id))
        {
            throw new JSException("ConstraintError: results are append-only.");
        }

        _results.Add((result.GetType(), JsonSerializer.Serialize(result, result.GetType(), Web)));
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

    public Task<ProgressData> GetAllAsync()
    {
        ThrowIfUnavailable();
        var answers = AnswerRecords.Parse(_results.Select(r => JsonDocument.Parse(r.Json).RootElement));
        return Task.FromResult(new ProgressData(Sessions, answers));
    }

    private List<T> Of<T>() => [.. _results.Where(r => r.Type == typeof(T)).Select(r => JsonSerializer.Deserialize<T>(r.Json, Web)!)];

    private sealed record IdOnly(Guid Id);

    private void ThrowIfUnavailable()
    {
        if (Unavailable)
        {
            throw new JSException("The operation is insecure.");
        }
    }
}
