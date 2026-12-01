using Headroom.Core.Audio;
using Headroom.Core.Eq;

namespace Headroom.Core.Training;

/// <summary>
/// A level of the high-pass exercise (ADR-0013): a reference has a console HPF at an unknown corner;
/// set yours until it sounds the same.
/// </summary>
/// <param name="Number">1-based level number.</param>
/// <param name="Summary">Short description.</param>
/// <param name="Kind">Slope of both filters: <see cref="FilterKind.HighPass"/> or <see cref="FilterKind.HighPass24"/>.</param>
/// <param name="LowHz">Lowest hidden corner.</param>
/// <param name="HighHz">Highest hidden corner.</param>
/// <param name="FullPointsOctaves">Full points within this error.</param>
/// <param name="ZeroPointsOctaves">No points from this error on. Tight enough that a fixed guess in the middle of the range scores little.</param>
public sealed record HighPassLevel(int Number, string Summary, FilterKind Kind, double LowHz, double HighHz, double FullPointsOctaves, double ZeroPointsOctaves)
{
    public const int QuestionCount = 5;

    /// <summary>Where the user's HPF starts: at the bottom, as a console's HPF when it is switched in.</summary>
    public const double StartHz = 20;
}

public static class HighPassCatalog
{
    public static IReadOnlyList<HighPassLevel> Levels { get; } =
    [
        new(1, "24 dB/oct · 50–400 Hz", FilterKind.HighPass24, 50, 400, FullPointsOctaves: 1.0 / 6, ZeroPointsOctaves: 1.0 / 2),
        new(2, "12 dB/oct · 50–400 Hz", FilterKind.HighPass, 50, 400, FullPointsOctaves: 1.0 / 6, ZeroPointsOctaves: 1.0 / 2),
        new(3, "24 dB/oct · 50–400 Hz, within 1/12 octave", FilterKind.HighPass24, 50, 400, FullPointsOctaves: 1.0 / 12, ZeroPointsOctaves: 1.0 / 3),
    ];

    public static HighPassLevel Level(int number) => Levels.FirstOrDefault(l => l.Number == number) ?? Levels[0];

    public static HighPassLevel? NextLevel(HighPassLevel level) => Levels.FirstOrDefault(l => l.Number == level.Number + 1);
}

/// <summary>One question: the hidden HPF and the user's starting HPF (same slope).</summary>
public sealed record HighPassQuestion(int Index, ProcessorSpec Hidden, ProcessorSpec Start);

/// <param name="OctavesOff">User's corner minus hidden corner, in octaves.</param>
public sealed record HighPassScore(double OctavesOff, int Points, int MaxPoints)
{
    public const int Max = 10;

    public Verdict Verdict => Points >= 8 ? Verdict.Correct : Points >= 5 ? Verdict.Close : Verdict.Wrong;

    public static HighPassScore For(HighPassLevel level, ProcessorSpec hidden, ProcessorSpec user)
    {
        ArgumentNullException.ThrowIfNull(level);
        ArgumentNullException.ThrowIfNull(hidden);
        ArgumentNullException.ThrowIfNull(user);
        var off = Math.Log2(user.FrequencyHz / hidden.FrequencyHz);
        var share = 1 - ((Math.Abs(off) - level.FullPointsOctaves) / (level.ZeroPointsOctaves - level.FullPointsOctaves));
        var points = (int)Math.Round(Max * Math.Clamp(share, 0, 1), MidpointRounding.AwayFromZero);
        return new HighPassScore(off, points, Max);
    }
}

/// <summary>A session of hidden high-passes to match (ADR-0013).</summary>
public sealed class HighPassSession : ISessionProgress
{
    private readonly ProcessorSpec?[] _answers;
    private readonly HighPassScore?[] _scores;

    private HighPassSession(HighPassLevel level, uint seed, IReadOnlyList<HighPassQuestion> questions)
    {
        Level = level;
        Seed = seed;
        Questions = questions;
        _answers = new ProcessorSpec?[questions.Count];
        _scores = new HighPassScore?[questions.Count];
    }

    public HighPassLevel Level { get; }

    public uint Seed { get; }

    public IReadOnlyList<HighPassQuestion> Questions { get; }

    public ExerciseKind Kind => ExerciseKind.HighPass;

    public int LevelNumber => Level.Number;

    public int QuestionCount => Questions.Count;

    public int CurrentIndex { get; private set; }

    public bool IsFinished => CurrentIndex >= Questions.Count;

    public HighPassQuestion Current => IsFinished ? throw new InvalidOperationException("The session is finished.") : Questions[CurrentIndex];

    public bool IsCurrentAnswered => !IsFinished && _scores[CurrentIndex] is not null;

    public int Points => _scores.Sum(s => s?.Points ?? 0);

    public int MaxPoints => _scores.Sum(s => s?.MaxPoints ?? 0);

    public int AnsweredCount => _scores.Count(s => s is not null);

    public ProcessorSpec? AnswerAt(int index) => _answers[index];

    public HighPassScore? ScoreAt(int index) => _scores[index];

    /// <param name="level">Level to train.</param>
    /// <param name="lowestUsableHz">Lowest band the playback device reproduces; corners below it can't be heard (ADR-0008).</param>
    /// <param name="seed">Seed of the question sequence.</param>
    /// <param name="questionCount">Questions in the session.</param>
    public static HighPassSession Create(HighPassLevel level, double lowestUsableHz, uint seed, int questionCount = HighPassLevel.QuestionCount)
    {
        ArgumentNullException.ThrowIfNull(level);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(questionCount);
        var low = Math.Max(level.LowHz, lowestUsableHz);
        var high = Math.Max(level.HighHz, low * 2);
        var random = new SeededRandom(seed);
        var questions = Enumerable.Range(0, questionCount).Select(i =>
        {
            var hz = EqBands.RoundFrequency(low * Math.Pow(high / low, random.NextDouble()));
            return new HighPassQuestion(i, HighPass.Of(level.Kind, hz), HighPass.Of(level.Kind, HighPassLevel.StartHz));
        }).ToList();
        return new HighPassSession(level, seed, questions);
    }

    public HighPassScore Answer(ProcessorSpec user)
    {
        ArgumentNullException.ThrowIfNull(user);
        var index = CurrentIndex;
        if (_scores[index] is { } existing)
        {
            return existing;
        }

        var answer = HighPass.Of(Level.Kind, Math.Clamp(user.FrequencyHz, EqLimits.MinFrequencyHz, EqLimits.MaxFrequencyHz));
        var score = HighPassScore.For(Level, Current.Hidden, answer);
        _answers[index] = answer;
        _scores[index] = score;
        return score;
    }

    public bool Next()
    {
        if (!IsCurrentAnswered)
        {
            throw new InvalidOperationException("Answer the current question first.");
        }

        CurrentIndex++;
        return !IsFinished;
    }
}
