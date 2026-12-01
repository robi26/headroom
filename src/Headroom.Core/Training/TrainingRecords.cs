using Headroom.Core.Audio;
using Headroom.Core.Listening;

namespace Headroom.Core.Training;

/// <summary>
/// A training session as stored in IndexedDB (ADR-0004). Sync-ready: a client-made id and UTC
/// timestamps. The totals are updated after every answer; the answers themselves are
/// <see cref="ResultRecord"/>s, which are never changed.
/// </summary>
public sealed record SessionRecord(
    Guid Id,
    ExerciseKind Kind,
    int Level,
    uint Seed,
    int QuestionCount,
    PlaybackDevice Device,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt,
    int Answered = 0,
    int Points = 0,
    int MaxPoints = 0,
    DateTimeOffset? CompletedAt = null,
    Guid? TrackId = null)
{
    public bool IsComplete => CompletedAt is not null;

    /// <summary>Share of the possible points, 0–1; 0 before the first answer.</summary>
    public double Accuracy => MaxPoints == 0 ? 0 : (double)Points / MaxPoints;
}

/// <summary>
/// One answered question (ADR-0004: append-only, so a later merge of two devices is a union).
/// It holds the question as well as the answer, so statistics never need to regenerate sessions.
/// </summary>
/// <summary>Any answered question as stored in the append-only results store (ADR-0004).</summary>
public interface IAnswerRecord
{
    Guid Id { get; }

    Guid SessionId { get; }
}

public sealed record ResultRecord(
    Guid Id,
    Guid SessionId,
    ExerciseKind Kind,
    int Level,
    int QuestionIndex,
    double FrequencyHz,
    double GainDb,
    double Q,
    double AnswerHz,
    GainDirection? AnswerDirection,
    int BandStepsOff,
    bool? DirectionCorrect,
    int Points,
    int MaxPoints,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt) : IAnswerRecord
{
    public static ResultRecord From(Guid sessionId, TrainingSession session, int index, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(session);
        var question = session.Questions[index];
        var answer = session.AnswerAt(index) ?? throw new InvalidOperationException($"Question {index + 1} is not answered.");
        var score = session.ScoreAt(index)!;
        return new ResultRecord(
            Guid.NewGuid(),
            sessionId,
            session.Level.Kind,
            session.Level.Number,
            index,
            question.FrequencyHz,
            question.GainDb,
            question.Q,
            session.AnswerBands[answer.BandIndex].CenterHz,
            answer.Direction,
            score.BandStepsOff,
            score.DirectionCorrect,
            score.Points,
            score.MaxPoints,
            now,
            now);
    }
}

/// <summary>One answered EQ correction question (ADR-0004: append-only), with both EQs.</summary>
/// <param name="Hidden">The EQ that changed the sound.</param>
/// <param name="Answer">The user's EQ.</param>
/// <param name="RemainingDb">RMS of what was left uncorrected (ADR-0007).</param>
/// <param name="HiddenDb">RMS of the hidden EQ alone.</param>
public sealed record CorrectionResultRecord(
    Guid Id,
    Guid SessionId,
    ExerciseKind Kind,
    int Level,
    int QuestionIndex,
    IReadOnlyList<ProcessorSpec> Hidden,
    IReadOnlyList<ProcessorSpec> Answer,
    double RemainingDb,
    double HiddenDb,
    int Points,
    int MaxPoints,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt) : IAnswerRecord
{
    public static CorrectionResultRecord From(Guid sessionId, CorrectionSession session, int index, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(session);
        var answer = session.AnswerAt(index) ?? throw new InvalidOperationException($"Question {index + 1} is not answered.");
        var score = session.ScoreAt(index)!;
        return new CorrectionResultRecord(
            Guid.NewGuid(),
            sessionId,
            ExerciseKind.EqCorrection,
            session.Level.Number,
            index,
            session.Questions[index].Hidden,
            answer,
            Math.Round(score.RemainingDb, 2),
            Math.Round(score.HiddenDb, 2),
            score.Points,
            score.MaxPoints,
            now,
            now);
    }
}

/// <summary>One ring (ADR-0013): where it rang, every cut, and how fast it was pulled.</summary>
/// <param name="Cuts">Frequencies cut, in order; the last one hit when <paramref name="Pulled"/>. Null in records stored before cuts were recorded.</param>
public sealed record RingOutResultRecord(
    Guid Id,
    Guid SessionId,
    ExerciseKind Kind,
    int Level,
    int QuestionIndex,
    double RingHz,
    ProcessorSpec Notch,
    bool Pulled,
    double? Seconds,
    double OctavesOff,
    IReadOnlyList<double>? Cuts,
    int Points,
    int MaxPoints,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt) : IAnswerRecord
{
    public static RingOutResultRecord From(Guid sessionId, RingOutSession session, int index, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(session);
        var notch = session.NotchAt(index) ?? throw new InvalidOperationException($"Question {index + 1} is not answered.");
        var score = session.ScoreAt(index)!;
        return new RingOutResultRecord(
            Guid.NewGuid(), sessionId, ExerciseKind.RingOut, session.Level.Number, index,
            session.Questions[index].FrequencyHz, notch, score.Pulled,
            score.Seconds is { } s ? Math.Round(s, 2) : null, Math.Round(score.OctavesOff, 3),
            [.. session.CutsAt(index)], score.Points, score.MaxPoints, now, now);
    }
}

/// <summary>One high-pass question (ADR-0013): the hidden and the user's corner.</summary>
public sealed record HighPassResultRecord(
    Guid Id,
    Guid SessionId,
    ExerciseKind Kind,
    int Level,
    int QuestionIndex,
    ProcessorSpec Hidden,
    ProcessorSpec Answer,
    double OctavesOff,
    int Points,
    int MaxPoints,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt) : IAnswerRecord
{
    public static HighPassResultRecord From(Guid sessionId, HighPassSession session, int index, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(session);
        var answer = session.AnswerAt(index) ?? throw new InvalidOperationException($"Question {index + 1} is not answered.");
        var score = session.ScoreAt(index)!;
        return new HighPassResultRecord(
            Guid.NewGuid(), sessionId, ExerciseKind.HighPass, session.Level.Number, index,
            session.Questions[index].Hidden, answer, Math.Round(score.OctavesOff, 3),
            score.Points, score.MaxPoints, now, now);
    }
}
