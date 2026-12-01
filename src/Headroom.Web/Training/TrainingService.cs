using Headroom.Core.Audio;
using Headroom.Core.Listening;
using Headroom.Core.Training;
using Headroom.Web.Listening;
using Headroom.Web.Storage;
using Microsoft.JSInterop;

namespace Headroom.Web.Training;

/// <summary>
/// Runs the active training session and stores it (ADR-0004, ADR-0007). It lives as long as the app,
/// so a session survives a trip to Explore and back. One session is active at a time; the typed
/// properties (<see cref="Active"/>, <see cref="ActiveCorrection"/>, ...) give it to the page that
/// runs that exercise. A browser that refuses storage does not stop training: the session runs, and
/// <see cref="StorageError"/> says that it is not being saved.
/// </summary>
public sealed class TrainingService(IProgressStore store, ListeningSetupService listening, TimeProvider time)
{
    /// <summary>Whichever session is active.</summary>
    public ISessionProgress? Current { get; private set; }

    /// <summary>The active band session (frequency recognition, EQ boost/cut ID).</summary>
    public TrainingSession? Active => Current as TrainingSession;

    public CorrectionSession? ActiveCorrection => Current as CorrectionSession;

    public RingOutSession? ActiveRingOut => Current as RingOutSession;

    public HighPassSession? ActiveHighPass => Current as HighPassSession;

    /// <summary>The user's track the active session plays; null for pink noise or a generated signal.</summary>
    public TrackInfo? Track { get; private set; }

    /// <summary>The stored form of <see cref="Current"/>, with its running totals.</summary>
    public SessionRecord? ActiveRecord { get; private set; }

    /// <summary>The browser's reason when a session or answer could not be saved; null while saving works.</summary>
    public string? StorageError { get; private set; }

    /// <summary>Starts a new band session at <paramref name="level"/>, replacing any active session.</summary>
    public async Task<TrainingSession> StartAsync(ExerciseLevel level, uint? seed = null)
    {
        ArgumentNullException.ThrowIfNull(level);
        var (device, lowest) = await DeviceAsync();
        return await BeginAsync(TrainingSession.Create(level, lowest, seed ?? NewSeed()), device, track: null);
    }

    /// <summary>Starts a new EQ correction session on pink noise or <paramref name="track"/>.</summary>
    public async Task<CorrectionSession> StartCorrectionAsync(CorrectionLevel level, TrackInfo? track, uint? seed = null)
    {
        ArgumentNullException.ThrowIfNull(level);
        var (device, lowest) = await DeviceAsync();
        var (low, high) = CorrectionCatalog.Range(ownTrack: track is not null, lowest);
        return await BeginAsync(CorrectionSession.Create(level, low, high, seed ?? NewSeed()), device, track);
    }

    /// <summary>Starts a new ring-out session on pink noise or <paramref name="track"/>.</summary>
    public async Task<RingOutSession> StartRingOutAsync(RingOutLevel level, TrackInfo? track, uint? seed = null)
    {
        ArgumentNullException.ThrowIfNull(level);
        var (device, lowest) = await DeviceAsync();
        return await BeginAsync(RingOutSession.Create(level, lowest, seed ?? NewSeed()), device, track);
    }

    /// <summary>Starts a new high-pass session on pink noise or <paramref name="track"/>.</summary>
    public async Task<HighPassSession> StartHighPassAsync(HighPassLevel level, TrackInfo? track, uint? seed = null)
    {
        ArgumentNullException.ThrowIfNull(level);
        var (device, lowest) = await DeviceAsync();
        return await BeginAsync(HighPassSession.Create(level, lowest, seed ?? NewSeed()), device, track);
    }

    /// <summary>Starts the same exercise and level again, on the same source.</summary>
    public Task<ISessionProgress> RestartAsync() => Current switch
    {
        TrainingSession s => Upcast(StartAsync(s.Level)),
        CorrectionSession s => Upcast(StartCorrectionAsync(s.Level, Track)),
        RingOutSession s => Upcast(StartRingOutAsync(s.Level, Track)),
        HighPassSession s => Upcast(StartHighPassAsync(s.Level, Track)),
        _ => throw new InvalidOperationException("No training session is active."),
    };

    /// <summary>
    /// Scores the current question at once and starts storing the answer. The score is ready before
    /// the save, so the result can show while <c>Saved</c> runs. Everything the save writes is
    /// captured here, so ending or restarting the session meanwhile can't change what is stored.
    /// </summary>
    public (QuestionScore Score, Task Saved) Answer(Answer answer)
    {
        var session = Active ?? throw new InvalidOperationException("No band session is active.");
        return Answer(session, session.IsCurrentAnswered, () => session.ScoreAt(session.CurrentIndex)!, () => session.Answer(answer),
            (id, index, now) => ResultRecord.From(id, session, index, now));
    }

    /// <summary>Scores and stores the user's EQ for the current correction question.</summary>
    public (CorrectionScore Score, Task Saved) AnswerCorrection(IReadOnlyList<ProcessorSpec> userBands)
    {
        var session = ActiveCorrection ?? throw new InvalidOperationException("No EQ correction session is active.");
        return Answer(session, session.IsCurrentAnswered, () => session.ScoreAt(session.CurrentIndex)!, () => session.Answer(userBands),
            (id, index, now) => CorrectionResultRecord.From(id, session, index, now));
    }

    /// <summary>
    /// Commits a cut at <paramref name="notchHz"/> (<paramref name="seconds"/> since the ring started, null
    /// before it started). A miss changes nothing stored yet; a hit, or the last allowed miss, ends the
    /// ring and stores it like any answer.
    /// </summary>
    public (RingCut Cut, Task Saved) CutRing(double notchHz, double? seconds)
    {
        var session = ActiveRingOut ?? throw new InvalidOperationException("No ring-out session is active.");
        var index = session.CurrentIndex;
        var cut = session.Cut(notchHz, seconds);
        return cut == RingCut.Miss
            ? (cut, Task.CompletedTask)
            : (cut, Store(session, (id, now) => RingOutResultRecord.From(id, session, index, now)));
    }

    /// <summary>Ends the current ring as missed (given up, or nobody pulled it in time) and stores it.</summary>
    public (RingOutScore Score, Task Saved) MissRing(double notchHz)
    {
        var session = ActiveRingOut ?? throw new InvalidOperationException("No ring-out session is active.");
        return Answer(session, session.IsCurrentAnswered, () => session.ScoreAt(session.CurrentIndex)!, () => session.Miss(notchHz),
            (id, index, now) => RingOutResultRecord.From(id, session, index, now));
    }

    /// <summary>Scores and stores the user's high-pass for the current question.</summary>
    public (HighPassScore Score, Task Saved) AnswerHighPass(ProcessorSpec userHighPass)
    {
        var session = ActiveHighPass ?? throw new InvalidOperationException("No high-pass session is active.");
        return Answer(session, session.IsCurrentAnswered, () => session.ScoreAt(session.CurrentIndex)!, () => session.Answer(userHighPass),
            (id, index, now) => HighPassResultRecord.From(id, session, index, now));
    }

    /// <summary>Scores the current band question and waits until the answer is stored.</summary>
    public async Task<QuestionScore> AnswerAsync(Answer answer)
    {
        var (score, saved) = Answer(answer);
        await saved;
        return score;
    }

    /// <summary>Moves to the next question. Returns false when the session is finished.</summary>
    public bool Next() => Current switch
    {
        TrainingSession s => s.Next(),
        CorrectionSession s => s.Next(),
        RingOutSession s => s.Next(),
        HighPassSession s => s.Next(),
        _ => throw new InvalidOperationException("No training session is active."),
    };

    /// <summary>Forgets the active session. What was answered stays stored.</summary>
    public void End()
    {
        Current = null;
        Track = null;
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

    private static async Task<ISessionProgress> Upcast<T>(Task<T> start)
        where T : ISessionProgress => await start;

    private async Task<(PlaybackDevice Device, double LowestHz)> DeviceAsync()
    {
        await listening.LoadAsync();
        var setup = listening.Current;
        return (setup?.Device ?? PlaybackDevice.Headphones, setup?.LowestUsableHz ?? 0);
    }

    private async Task<T> BeginAsync<T>(T session, PlaybackDevice device, TrackInfo? track)
        where T : ISessionProgress
    {
        Current = session;
        Track = track;
        var now = time.GetUtcNow();
        var seed = session switch
        {
            TrainingSession s => s.Seed,
            CorrectionSession s => s.Seed,
            RingOutSession s => s.Seed,
            HighPassSession s => s.Seed,
            _ => 0u,
        };
        var record = new SessionRecord(Guid.NewGuid(), session.Kind, session.LevelNumber, seed, session.QuestionCount, device, now, now, TrackId: track?.Id);
        ActiveRecord = record;
        StorageError = null;
        await SaveAsync(() => store.SaveSessionAsync(record));
        return session;
    }

    /// <summary>
    /// Shared by every Answer method: score at once, then save the answer and the updated session from
    /// values captured now. An already answered question returns its score and saves nothing.
    /// </summary>
    private (TScore Score, Task Saved) Answer<TScore>(
        ISessionProgress session,
        bool alreadyAnswered,
        Func<TScore> existing,
        Func<TScore> score,
        Func<Guid, int, DateTimeOffset, IAnswerRecord> record)
    {
        if (alreadyAnswered)
        {
            return (existing(), Task.CompletedTask);
        }

        var index = session.CurrentIndex;
        var result = score();
        return (result, Store(session, (id, now) => record(id, index, now)));
    }

    /// <summary>Saves an answer and the updated session, from values captured now.</summary>
    private Task Store(ISessionProgress session, Func<Guid, DateTimeOffset, IAnswerRecord> record)
    {
        var now = time.GetUtcNow();
        var sessionRecord = ActiveRecord ?? throw new InvalidOperationException("No training session is active.");
        var answer = record(sessionRecord.Id, now);
        var updated = sessionRecord with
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
            await store.AddResultAsync(answer);
            await store.SaveSessionAsync(updated);
        });
    }

    private static uint NewSeed() => (uint)Random.Shared.NextInt64(uint.MaxValue);

    private async Task SaveAsync(Func<Task> save)
    {
        try
        {
            await save();
        }
        catch (JSException ex)
        {
            // The browser's reason; pages show it inside the Training.StorageError text.
            StorageError = ex.Message;
        }
    }
}
