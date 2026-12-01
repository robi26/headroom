using Headroom.Core.Frequencies;

namespace Headroom.Core.Training;

/// <summary>
/// A run of questions at one level (ADR-0007). All questions are drawn up front from the seed, so
/// the same seed, level and answer bands always give the same session.
/// </summary>
public sealed class TrainingSession : ISessionProgress
{
    public const int DefaultQuestionCount = 10;

    private readonly Answer?[] _answers;
    private readonly QuestionScore?[] _scores;

    private TrainingSession(ExerciseLevel level, IReadOnlyList<OctaveBand> answerBands, uint seed, IReadOnlyList<Question> questions)
    {
        Level = level;
        AnswerBands = answerBands;
        Seed = seed;
        Questions = questions;
        _answers = new Answer?[questions.Count];
        _scores = new QuestionScore?[questions.Count];
    }

    public ExerciseLevel Level { get; }

    public ExerciseKind Kind => Level.Kind;

    public int LevelNumber => Level.Number;

    public int QuestionCount => Questions.Count;

    /// <summary>The level's bands that the playback device can reproduce; the answer options.</summary>
    public IReadOnlyList<OctaveBand> AnswerBands { get; }

    public uint Seed { get; }

    public IReadOnlyList<Question> Questions { get; }

    /// <summary>Index of the current question; equals the question count once the session is finished.</summary>
    public int CurrentIndex { get; private set; }

    public bool IsFinished => CurrentIndex >= Questions.Count;

    public Question Current => IsFinished
        ? throw new InvalidOperationException("The session is finished.")
        : Questions[CurrentIndex];

    /// <summary>True when the current question has been answered and its result is showing.</summary>
    public bool IsCurrentAnswered => !IsFinished && _scores[CurrentIndex] is not null;

    public int Points => _scores.Sum(s => s?.Points ?? 0);

    /// <summary>Most points the answered questions could have given.</summary>
    public int MaxPoints => _scores.Sum(s => s?.MaxPoints ?? 0);

    public int AnsweredCount => _scores.Count(s => s is not null);

    public Answer? AnswerAt(int index) => _answers[index];

    public QuestionScore? ScoreAt(int index) => _scores[index];

    /// <param name="level">Level to train.</param>
    /// <param name="lowestUsableHz">Lowest band the playback device reproduces (ADR-0008).</param>
    /// <param name="seed">Seed of the question sequence.</param>
    /// <param name="questionCount">Questions in the session.</param>
    public static TrainingSession Create(ExerciseLevel level, double lowestUsableHz, uint seed, int questionCount = DefaultQuestionCount)
    {
        ArgumentNullException.ThrowIfNull(level);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(questionCount);
        var bands = level.BandsFor(lowestUsableHz);
        if (bands.Count < 2)
        {
            throw new ArgumentException($"Level {level.Number} has fewer than two bands at or above {lowestUsableHz} Hz.", nameof(lowestUsableHz));
        }

        var random = new SeededRandom(seed);
        var questions = new List<Question>(questionCount);
        var previous = -1;
        for (var i = 0; i < questionCount; i++)
        {
            // Never the same band twice in a row: a repeat sounds like "nothing changed".
            var band = random.Next(previous < 0 ? bands.Count : bands.Count - 1);
            if (previous >= 0 && band >= previous)
            {
                band++;
            }

            previous = band;
            questions.Add(level.Kind == ExerciseKind.EqBandId
                ? EqQuestion(level, i, band, bands[band].CenterHz, random)
                : new Question(level.Kind, i, band, bands[band].CenterHz));
        }

        return new TrainingSession(level, bands, seed, questions);
    }

    /// <summary>Scores the current question. A question is answered once; later calls return the first score.</summary>
    public QuestionScore Answer(Answer answer, ScoringRules? rules = null)
    {
        ArgumentNullException.ThrowIfNull(answer);
        var index = CurrentIndex;
        if (_scores[index] is { } existing)
        {
            return existing;
        }

        var score = Scoring.Score(Level, AnswerBands, Current, answer, rules);
        _answers[index] = answer;
        _scores[index] = score;
        return score;
    }

    /// <summary>Moves on after the current question was answered. Returns false when the session is finished.</summary>
    public bool Next()
    {
        if (!IsCurrentAnswered)
        {
            throw new InvalidOperationException("Answer the current question first.");
        }

        CurrentIndex++;
        return !IsFinished;
    }

    private static Question EqQuestion(ExerciseLevel level, int index, int band, double frequencyHz, SeededRandom random)
    {
        var direction = level.WithCuts && random.NextDouble() < 0.5 ? GainDirection.Cut : GainDirection.Boost;
        var gain = direction == GainDirection.Cut ? -level.GainDb : level.GainDb;
        return new Question(level.Kind, index, band, frequencyHz, direction, gain);
    }
}
