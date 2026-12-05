using Headroom.Core.Progress;
using Headroom.Core.Training;

namespace Headroom.Web.Storage;

/// <summary>Training sessions and answers kept in the browser (ADR-0004). Throws JSException when storage is unavailable.</summary>
public interface IProgressStore
{
    /// <summary>Creates or updates a session.</summary>
    Task SaveSessionAsync(SessionRecord session);

    /// <summary>Adds one answered question of any exercise. Results are append-only.</summary>
    Task AddResultAsync(IAnswerRecord result);

    /// <summary>The newest sessions first.</summary>
    Task<IReadOnlyList<SessionRecord>> GetRecentSessionsAsync(int limit);

    /// <summary>The answers of one session, in question order.</summary>
    Task<IReadOnlyList<ResultRecord>> GetResultsAsync(Guid sessionId);

    /// <summary>Every session and every answer of every exercise, for statistics.</summary>
    Task<ProgressData> GetAllAsync();
}
