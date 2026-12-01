using Headroom.Core.Training;

namespace Headroom.Web.Storage;

/// <summary>Training sessions and answers kept in the browser (ADR-0004). Throws JSException when storage is unavailable.</summary>
public interface IProgressStore
{
    /// <summary>Creates or updates a session.</summary>
    Task SaveSessionAsync(SessionRecord session);

    /// <summary>Adds one answered question. Results are append-only.</summary>
    Task AddResultAsync(ResultRecord result);

    /// <summary>Adds one answered EQ correction question.</summary>
    Task AddCorrectionResultAsync(CorrectionResultRecord result);

    /// <summary>The newest sessions first.</summary>
    Task<IReadOnlyList<SessionRecord>> GetRecentSessionsAsync(int limit);

    /// <summary>The answers of one session, in question order.</summary>
    Task<IReadOnlyList<ResultRecord>> GetResultsAsync(Guid sessionId);
}
