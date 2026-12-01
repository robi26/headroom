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
    DateTimeOffset? CompletedAt = null)
{
    public bool IsComplete => CompletedAt is not null;

    /// <summary>Share of the possible points, 0–1; 0 before the first answer.</summary>
    public double Accuracy => MaxPoints == 0 ? 0 : (double)Points / MaxPoints;
}

/// <summary>
/// One answered question (ADR-0004: append-only, so a later merge of two devices is a union).
/// It holds the question as well as the answer, so statistics never need to regenerate sessions.
/// </summary>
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
    DateTimeOffset UpdatedAt)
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
