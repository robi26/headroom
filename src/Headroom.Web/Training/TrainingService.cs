using Headroom.Core.Audio;
using Headroom.Core.Listening;
using Headroom.Core.Training;
using Headroom.Web.Listening;
using Headroom.Web.Storage;
using Microsoft.JSInterop;

namespace Headroom.Web.Training;

/// <summary>
/// Runs the active training session and stores it (ADR-0004, ADR-0007). It lives as long as the app,
/// so a session survives a trip to Explore ("Open in Explore") and back. One session is active at a
/// time: a band session (<see cref="Active"/>) or an EQ correction session (<see cref="ActiveCorrection"/>).
/// A browser that refuses storage does not stop training: the session runs, and
/// <see cref="StorageError"/> says that it is not being saved.
/// </summary>
public sealed class TrainingService(IProgressStore store, ListeningSetupService listening, TimeProvider time)
{
    /// <summary>The active band session (frequency recognition, EQ boost/cut ID).</summary>
    public TrainingSession? Active { get; private set; }

    /// <summary>The active EQ correction session.</summary>
    public CorrectionSession? ActiveCorrection { get; private set; }

    /// <summary>The user's track an EQ correction session plays; null for pink noise.</summary>
    public TrackInfo? CorrectionTrack { get; private set; }

    /// <summary>Whichever session is active.</summary>
    public ISessionProgress? Current => (ISessionProgress?)Active ?? ActiveCorrection;

    /// <summary>The stored form of <see cref="Current"/>, with its running totals.</summary>
    public SessionRecord? ActiveRecord { get; private set; }

    /// <summary>Set when a session or answer could not be saved.</summary>
    public string? StorageError { get; private set; }

    /// <summary>Starts a new band session at <paramref name="level"/>, replacing any active session.</summary>
    public async Task<TrainingSession> StartAsync(ExerciseLevel level, uint? seed = null)
    {
        ArgumentNullException.ThrowIfNull(level);
        var (device, lowest) = await DeviceAsync();
        var session = TrainingSession.Create(level, lowest, seed ?? NewSeed());
        End();
        Active = session;
        await BeginAsync(session, session.Seed, device, trackId: null);
        return session;
    }

    /// <summary>Starts a new EQ correction session on pink noise or <paramref name="track"/>, replacing any active session.</summary>
    public async Task<CorrectionSession> StartCorrectionAsync(CorrectionLevel level, TrackInfo? track, uint? seed = null)
    {
        ArgumentNullException.ThrowIfNull(level);
        var (device, lowest) = await DeviceAsync();
        var (low, high) = CorrectionCatalog.Range(ownTrack: track is not null, lowest);
        var session = CorrectionSession.Create(level, low, high, seed ?? NewSeed());
        End();
        ActiveCorrection = session;
        CorrectionTrack = track;
        await BeginAsync(session, session.Seed, device, track?.Id);
        return session;
    }

    /// <summary>
    /// Scores the current question at once and starts storing the answer. The score is ready before
    /// the save, so the result can show while <c>Saved</c> runs. Everything the save writes is
    /// captured here, so ending or restarting the session meanwhile can't change what is stored.
    /// </summary>
    public (QuestionScore Score, Task Saved) Answer(Answer answer)
    {
        var session = Active ?? throw new InvalidOperationException("No band session is active.");
        var index = session.CurrentIndex;
        if (session.IsCurrentAnswered)
        {
            return (session.ScoreAt(index)!, Task.CompletedTask);
        }

        var score = session.Answer(answer);
        var now = time.GetUtcNow();
        var result = ResultRecord.From(RequireRecord().Id, session, index, now);
        return (score, Store(session, now, () => store.AddResultAsync(result)));
    }

    /// <summary>Scores and stores the user's EQ for the current correction question, like <see cref="Answer(Core.Training.Answer)"/>.</summary>
    public (CorrectionScore Score, Task Saved) AnswerCorrection(IReadOnlyList<ProcessorSpec> userBands)
    {
        var session = ActiveCorrection ?? throw new InvalidOperationException("No EQ correction session is active.");
        var index = session.CurrentIndex;
        if (session.IsCurrentAnswered)
        {
            return (session.ScoreAt(index)!, Task.CompletedTask);
        }

        var score = session.Answer(userBands);
        var now = time.GetUtcNow();
        var result = CorrectionResultRecord.From(RequireRecord().Id, session, index, now);
        return (score, Store(session, now, () => store.AddCorrectionResultAsync(result)));
    }

    /// <summary>Scores the current band question and waits until the answer is stored.</summary>
    public async Task<QuestionScore> AnswerAsync(Answer answer)
    {
        var (score, saved) = Answer(answer);
        await saved;
        return score;
    }

    /// <summary>Moves to the next question. Returns false when the session is finished.</summary>
    public bool Next() => Active?.Next() ?? ActiveCorrection?.Next() ?? throw new InvalidOperationException("No training session is active.");

    /// <summary>Forgets the active session. What was answered stays stored.</summary>
    public void End()
    {
        Active = null;
        ActiveCorrection = null;
        CorrectionTrack = null;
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

    private async Task<(PlaybackDevice Device, double LowestHz)> DeviceAsync()
    {
        await listening.LoadAsync();
        var setup = listening.Current;
        return (setup?.Device ?? PlaybackDevice.Headphones, setup?.LowestUsableHz ?? 0);
    }

    private async Task BeginAsync(ISessionProgress session, uint seed, PlaybackDevice device, Guid? trackId)
    {
        var now = time.GetUtcNow();
        var record = new SessionRecord(Guid.NewGuid(), session.Kind, session.LevelNumber, seed, session.QuestionCount, device, now, now, TrackId: trackId);
        ActiveRecord = record;
        StorageError = null;
        await SaveAsync(() => store.SaveSessionAsync(record));
    }

    /// <summary>Updates the session's totals and saves the answer, then the session, from values captured now.</summary>
    private Task Store(ISessionProgress session, DateTimeOffset now, Func<Task> addResult)
    {
        var updated = RequireRecord() with
        {
            Answered = session.AnsweredCount,
            Points = session.Points,
            MaxPoints = session.MaxPoints,
            UpdatedAt = now,
            CompletedAt = session.AnsweredCount == session.QuestionCount ? now : null,
        };
        ActiveRecord = updated;
        return SaveAsync(async () =>
        {
            await addResult();
            await store.SaveSessionAsync(updated);
        });
    }

    private SessionRecord RequireRecord() =>
        ActiveRecord ?? throw new InvalidOperationException("No training session is active.");

    private static uint NewSeed() => (uint)Random.Shared.NextInt64(uint.MaxValue);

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
