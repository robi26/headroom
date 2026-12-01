using Headroom.Core.Listening;
using Headroom.Core.Training;
using Headroom.Web.Listening;
using Headroom.Web.Storage;
using Microsoft.JSInterop;

namespace Headroom.Web.Training;

/// <summary>
/// Runs the active training session and stores it (ADR-0004, ADR-0007). It lives as long as the app,
/// so a session survives a trip to Explore ("Open in Explore") and back.
/// A browser that refuses storage does not stop training: the session runs, and
/// <see cref="StorageError"/> says that it is not being saved.
/// </summary>
public sealed class TrainingService(IProgressStore store, ListeningSetupService listening, TimeProvider time)
{
    public TrainingSession? Active { get; private set; }

    /// <summary>The stored form of <see cref="Active"/>, with its running totals.</summary>
    public SessionRecord? ActiveRecord { get; private set; }

    /// <summary>Set when a session or answer could not be saved.</summary>
    public string? StorageError { get; private set; }

    /// <summary>An active session of this exercise that still has questions left.</summary>
    public TrainingSession? Unfinished(ExerciseKind kind) =>
        Active is { IsFinished: false } session && session.Level.Kind == kind ? session : null;

    /// <summary>Starts a new session at <paramref name="level"/>, replacing any active one.</summary>
    public async Task<TrainingSession> StartAsync(ExerciseLevel level, uint? seed = null)
    {
        ArgumentNullException.ThrowIfNull(level);
        await listening.LoadAsync();
        var setup = listening.Current;
        var device = setup?.Device ?? PlaybackDevice.Headphones;
        var lowest = setup?.LowestUsableHz ?? 0;
        var session = TrainingSession.Create(level, lowest, seed ?? (uint)Random.Shared.NextInt64(uint.MaxValue));

        var now = time.GetUtcNow();
        Active = session;
        ActiveRecord = new SessionRecord(Guid.NewGuid(), level.Kind, level.Number, session.Seed, session.Questions.Count, device, now, now);
        StorageError = null;
        await SaveAsync(() => store.SaveSessionAsync(ActiveRecord));
        return session;
    }

    /// <summary>
    /// Scores the current question at once and starts storing the answer. The score is ready before
    /// the save, so the result can show while <c>Saved</c> runs. Everything the save writes is
    /// captured here, so ending or restarting the session meanwhile can't change what is stored.
    /// </summary>
    public (QuestionScore Score, Task Saved) Answer(Answer answer)
    {
        var (session, record) = RequireActive();
        var index = session.CurrentIndex;
        if (session.IsCurrentAnswered)
        {
            return (session.ScoreAt(index)!, Task.CompletedTask);
        }

        var score = session.Answer(answer);
        var now = time.GetUtcNow();
        var updated = record with
        {
            Answered = session.AnsweredCount,
            Points = session.Points,
            MaxPoints = session.MaxPoints,
            UpdatedAt = now,
            CompletedAt = session.AnsweredCount == session.Questions.Count ? now : null,
        };
        var result = ResultRecord.From(record.Id, session, index, now);
        ActiveRecord = updated;
        var saved = SaveAsync(async () =>
        {
            await store.AddResultAsync(result);
            await store.SaveSessionAsync(updated);
        });
        return (score, saved);
    }

    /// <summary>Scores the current question and waits until the answer is stored.</summary>
    public async Task<QuestionScore> AnswerAsync(Answer answer)
    {
        var (score, saved) = Answer(answer);
        await saved;
        return score;
    }

    /// <summary>Moves to the next question. Returns false when the session is finished.</summary>
    public bool Next() => RequireActive().Session.Next();

    /// <summary>Forgets the active session. What was answered stays stored.</summary>
    public void End()
    {
        Active = null;
        ActiveRecord = null;
    }

    public async Task<IReadOnlyList<SessionRecord>> RecentSessionsAsync(int limit)
    {
        try
        {
            return await store.GetRecentSessionsAsync(limit);
        }
        catch (JSException)
        {
            return [];
        }
    }

    private (TrainingSession Session, SessionRecord Record) RequireActive() =>
        Active is { } session && ActiveRecord is { } record
            ? (session, record)
            : throw new InvalidOperationException("No training session is active.");

    private async Task SaveAsync(Func<Task> save)
    {
        try
        {
            await save();
        }
        catch (JSException ex)
        {
            StorageError = $"Your results can't be saved in this browser, so they last for this visit only. ({ex.Message})";
        }
    }
}
