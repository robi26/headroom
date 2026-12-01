using Headroom.Core.Audio;
using Headroom.Core.Eq;
using Headroom.Core.Frequencies;

namespace Headroom.Core.Training;

/// <summary>
/// A level of the ring-out exercise (ADR-0013): a feedback-like ring builds up on the program; pull
/// it with a narrow notch as fast as you can, as at FOH or on a wedge.
/// </summary>
/// <param name="Number">1-based level number.</param>
/// <param name="Summary">Short description.</param>
/// <param name="LowHz">Lowest ring frequency.</param>
/// <param name="HighHz">Highest ring frequency.</param>
/// <param name="StartDb">Level of the ring when it starts, in dBFS (pink noise is at -18 dBFS RMS).</param>
/// <param name="GrowDbPerSecond">How fast the ring grows until it is pulled.</param>
public sealed record RingOutLevel(int Number, string Summary, double LowHz, double HighHz, double StartDb, double GrowDbPerSecond)
{
    public const int QuestionCount = 5;

    /// <summary>The loudest a ring gets; the safety limiter stays in place above it (ADR-0008).</summary>
    public const double MaxDb = -9;

    /// <summary>The notch every question starts with: a narrow console bell cut.</summary>
    public const double NotchGainDb = -12;

    public const double NotchQ = 8;

    /// <summary>The ring stops once the notch cuts it by at least this much (the loop gain falls below 1).</summary>
    public const double PullDb = 6;

    /// <summary>A ring not pulled by then counts as missed.</summary>
    public static readonly TimeSpan Timeout = TimeSpan.FromSeconds(25);
}

/// <summary>Ring-out levels. Tuning (ADR-0007).</summary>
public static class RingOutCatalog
{
    public static IReadOnlyList<RingOutLevel> Levels { get; } =
    [
        new(1, "Clear ring · 250 Hz–4 kHz", 250, 4000, StartDb: -30, GrowDbPerSecond: 2),
        new(2, "Quiet start · 250 Hz–4 kHz", 250, 4000, StartDb: -42, GrowDbPerSecond: 1.5),
        new(3, "Quiet start · 125 Hz–8 kHz", 125, 8000, StartDb: -42, GrowDbPerSecond: 1.5),
    ];

    public static RingOutLevel Level(int number) => Levels.FirstOrDefault(l => l.Number == number) ?? Levels[0];

    public static RingOutLevel? NextLevel(RingOutLevel level) => Levels.FirstOrDefault(l => l.Number == level.Number + 1);
}

/// <summary>One ring: where it rings, when it starts after Play, and where the notch starts.</summary>
public sealed record RingQuestion(int Index, double FrequencyHz, double DelaySeconds, ProcessorSpec NotchStart);

/// <summary>How a ring was handled.</summary>
/// <param name="Pulled">The notch stopped the ring before the timeout.</param>
/// <param name="Seconds">Time from the ring's start to the pull; null when missed.</param>
/// <param name="OctavesOff">Notch centre minus ring frequency in octaves, when the question ended.</param>
public sealed record RingOutScore(bool Pulled, double? Seconds, double OctavesOff, int Points, int MaxPoints)
{
    public const int Max = 10;

    /// <summary>Full points within this time; one point less for every <see cref="SecondsPerPoint"/> after it.</summary>
    public const double FullPointsSeconds = 4;

    public const double SecondsPerPoint = 2;

    /// <summary>A ring that was pulled is always worth something.</summary>
    public const int MinPulledPoints = 3;

    public Verdict Verdict => Points >= 8 ? Verdict.Correct : Points >= 5 ? Verdict.Close : Verdict.Wrong;

    public static RingOutScore For(bool pulled, double? seconds, double octavesOff)
    {
        if (!pulled || seconds is not { } s)
        {
            return new RingOutScore(false, null, octavesOff, 0, Max);
        }

        var lost = Math.Max(0, Math.Ceiling((s - FullPointsSeconds) / SecondsPerPoint));
        var points = (int)Math.Max(MinPulledPoints, Max - lost);
        return new RingOutScore(true, s, octavesOff, points, Max);
    }
}

/// <summary>A session of rings to pull (ADR-0013). Questions are drawn up front from the seed.</summary>
public sealed class RingOutSession : ISessionProgress
{
    private readonly ProcessorSpec?[] _notches;
    private readonly RingOutScore?[] _scores;

    private RingOutSession(RingOutLevel level, uint seed, IReadOnlyList<RingQuestion> questions)
    {
        Level = level;
        Seed = seed;
        Questions = questions;
        _notches = new ProcessorSpec?[questions.Count];
        _scores = new RingOutScore?[questions.Count];
    }

    public RingOutLevel Level { get; }

    public uint Seed { get; }

    public IReadOnlyList<RingQuestion> Questions { get; }

    public ExerciseKind Kind => ExerciseKind.RingOut;

    public int LevelNumber => Level.Number;

    public int QuestionCount => Questions.Count;

    public int CurrentIndex { get; private set; }

    public bool IsFinished => CurrentIndex >= Questions.Count;

    public RingQuestion Current => IsFinished ? throw new InvalidOperationException("The session is finished.") : Questions[CurrentIndex];

    public bool IsCurrentAnswered => !IsFinished && _scores[CurrentIndex] is not null;

    public int Points => _scores.Sum(s => s?.Points ?? 0);

    public int MaxPoints => _scores.Sum(s => s?.MaxPoints ?? 0);

    public int AnsweredCount => _scores.Count(s => s is not null);

    public ProcessorSpec? NotchAt(int index) => _notches[index];

    public RingOutScore? ScoreAt(int index) => _scores[index];

    /// <param name="level">Level to train.</param>
    /// <param name="lowestUsableHz">Lowest band the playback device reproduces (ADR-0008).</param>
    /// <param name="seed">Seed of the question sequence.</param>
    /// <param name="questionCount">Questions in the session.</param>
    public static RingOutSession Create(RingOutLevel level, double lowestUsableHz, uint seed, int questionCount = RingOutLevel.QuestionCount)
    {
        ArgumentNullException.ThrowIfNull(level);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(questionCount);
        var low = Math.Max(level.LowHz, lowestUsableHz * 1.5);
        var high = level.HighHz;
        var random = new SeededRandom(seed);
        var questions = new List<RingQuestion>(questionCount);
        var previous = 0.0;
        for (var i = 0; i < questionCount; i++)
        {
            double hz;
            var attempts = 0;
            do
            {
                hz = EqBands.RoundFrequency(low * Math.Pow(high / low, random.NextDouble()));
            }
            while (++attempts < 50 && previous > 0 && FrequencyMath.OctaveDistance(hz, previous) < 1);

            previous = hz;
            var delay = Math.Round(1.5 + (random.NextDouble() * 2), 1);
            questions.Add(new RingQuestion(i, hz, delay, NotchStart(hz)));
        }

        return new RingOutSession(level, seed, questions);
    }

    /// <summary>How much <paramref name="notch"/> cuts at <paramref name="ringHz"/>, in dB (positive = cut).</summary>
    public static double CutDb(ProcessorSpec notch, double ringHz) =>
        -EqCurve.ResponseDb([notch], ringHz);

    /// <summary>True when <paramref name="notch"/> cuts the ring enough to stop it.</summary>
    public static bool Pulls(ProcessorSpec notch, double ringHz) => CutDb(notch, ringHz) >= RingOutLevel.PullDb;

    /// <summary>Ends the current question: pulled after <paramref name="seconds"/>, or missed when null.</summary>
    public RingOutScore Answer(ProcessorSpec notch, double? seconds)
    {
        ArgumentNullException.ThrowIfNull(notch);
        var index = CurrentIndex;
        if (_scores[index] is { } existing)
        {
            return existing;
        }

        var ring = Current.FrequencyHz;
        var pulled = seconds is not null && Pulls(notch, ring);
        var score = RingOutScore.For(pulled, pulled ? seconds : null, Math.Log2(notch.FrequencyHz / ring));
        _notches[index] = notch;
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

    /// <summary>The notch starts two to three octaves away from the ring, on the side with more room.</summary>
    private static ProcessorSpec NotchStart(double ringHz)
    {
        var start = ringHz < 1000 ? Math.Min(ringHz * 6, 12000) : Math.Max(ringHz / 6, 60);
        return new ProcessorSpec(FilterKind.Peaking, EqBands.RoundFrequency(start), RingOutLevel.NotchGainDb, RingOutLevel.NotchQ);
    }
}
