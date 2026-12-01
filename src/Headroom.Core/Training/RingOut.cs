using Headroom.Core.Audio;
using Headroom.Core.Eq;
using Headroom.Core.Frequencies;

namespace Headroom.Core.Training;

/// <summary>
/// A level of the ring-out exercise (ADR-0013): a feedback-like ring builds up on the program. As at a
/// console, you set the notch's frequency with its gain at 0 dB, then cut: only the frequency you
/// commit to counts, so sweeping across the spectrum doesn't find the ring.
/// </summary>
/// <param name="Number">1-based level number.</param>
/// <param name="Summary">Short description.</param>
/// <param name="LowHz">Lowest ring frequency.</param>
/// <param name="HighHz">Highest ring frequency.</param>
/// <param name="StartDb">Level of the ring when it starts, in dBFS (pink noise is at -18 dBFS RMS).</param>
/// <param name="GrowDbPerSecond">How fast the ring grows until it is pulled.</param>
/// <param name="ToleranceOctaves">A cut this close to the ring pulls it.</param>
public sealed record RingOutLevel(
    int Number,
    string Summary,
    double LowHz,
    double HighHz,
    double StartDb,
    double GrowDbPerSecond,
    double ToleranceOctaves)
{
    /// <summary>Q of the notch: its bandwidth is the hit window (twice the tolerance), so a hit also looks like one.</summary>
    public double NotchQ => Math.Round(FrequencyMath.QFromBandwidthOctaves(2 * ToleranceOctaves), 2);

    public const int QuestionCount = 5;

    /// <summary>The loudest a ring gets; the safety limiter stays in place above it (ADR-0008).</summary>
    public const double MaxDb = -9;

    /// <summary>The gain of a cut.</summary>
    public const double NotchGainDb = -12;

    /// <summary>Cuts that miss before the ring counts as missed.</summary>
    public const int MaxMisses = 3;

    /// <summary>A ring not pulled by then counts as missed.</summary>
    public static readonly TimeSpan Timeout = TimeSpan.FromSeconds(30);

    /// <summary>True when a cut at <paramref name="notchHz"/> is close enough to pull a ring at <paramref name="ringHz"/>.</summary>
    public bool Hits(double notchHz, double ringHz) =>
        FrequencyMath.OctaveDistance(notchHz, ringHz) <= ToleranceOctaves + 1e-9;
}

/// <summary>Ring-out levels. Tuning (ADR-0007).</summary>
public static class RingOutCatalog
{
    public static IReadOnlyList<RingOutLevel> Levels { get; } =
    [
        new(1, "Clear ring · 250 Hz–4 kHz · ±1/4 oct", 250, 4000, StartDb: -30, GrowDbPerSecond: 2, ToleranceOctaves: 1.0 / 4),
        new(2, "Clear ring · 250 Hz–4 kHz · ±1/6 oct", 250, 4000, StartDb: -30, GrowDbPerSecond: 2, ToleranceOctaves: 1.0 / 6),
        new(3, "Quiet start · 125 Hz–8 kHz · ±1/6 oct", 125, 8000, StartDb: -42, GrowDbPerSecond: 1.5, ToleranceOctaves: 1.0 / 6),
        new(4, "Quiet start · 125 Hz–8 kHz · ±1/12 oct", 125, 8000, StartDb: -42, GrowDbPerSecond: 1.5, ToleranceOctaves: 1.0 / 12),
    ];

    public static RingOutLevel Level(int number) => Levels.FirstOrDefault(l => l.Number == number) ?? Levels[0];

    public static RingOutLevel? NextLevel(RingOutLevel level) => Levels.FirstOrDefault(l => l.Number == level.Number + 1);
}

/// <summary>One ring: where it rings, when it starts after Play, and where the notch starts.</summary>
public sealed record RingQuestion(int Index, double FrequencyHz, double DelaySeconds, ProcessorSpec NotchStart);

/// <summary>What a cut did.</summary>
public enum RingCut
{
    /// <summary>On the ring: it dies away, the question is answered.</summary>
    Hit,

    /// <summary>Off the ring: the cut is undone and the ring keeps growing.</summary>
    Miss,

    /// <summary>The last allowed miss: the ring counts as missed, the question is answered.</summary>
    Out,
}

/// <summary>How a ring was handled.</summary>
/// <param name="Pulled">A cut hit the ring before the timeout.</param>
/// <param name="Seconds">Time from the ring's start to the hit; null when missed.</param>
/// <param name="OctavesOff">Last cut (or the notch, if never cut) minus the ring, in octaves.</param>
/// <param name="Misses">Cuts that missed.</param>
public sealed record RingOutScore(bool Pulled, double? Seconds, double OctavesOff, int Misses, int Points, int MaxPoints)
{
    public const int Max = 10;

    /// <summary>Full points within this time; one point less for every <see cref="SecondsPerPoint"/> after it.</summary>
    public const double FullPointsSeconds = 5;

    public const double SecondsPerPoint = 2;

    /// <summary>Each cut that missed costs this much: enough that cutting blindly across the range doesn't pay.</summary>
    public const int MissPenalty = 4;

    /// <summary>A ring that was pulled is always worth something.</summary>
    public const int MinPulledPoints = 1;

    public Verdict Verdict => Points >= 8 ? Verdict.Correct : Points >= 5 ? Verdict.Close : Verdict.Wrong;

    public static RingOutScore For(bool pulled, double? seconds, double octavesOff, int misses)
    {
        if (!pulled || seconds is not { } s)
        {
            return new RingOutScore(false, null, octavesOff, misses, 0, Max);
        }

        var lost = Math.Max(0, Math.Ceiling((s - FullPointsSeconds) / SecondsPerPoint)) + (misses * MissPenalty);
        var points = (int)Math.Max(MinPulledPoints, Max - lost);
        return new RingOutScore(true, s, octavesOff, misses, points, Max);
    }
}

/// <summary>A session of rings to pull (ADR-0013). Questions are drawn up front from the seed.</summary>
public sealed class RingOutSession : ISessionProgress
{
    private readonly List<double>[] _cuts;
    private readonly ProcessorSpec?[] _notches;
    private readonly RingOutScore?[] _scores;

    private RingOutSession(RingOutLevel level, uint seed, IReadOnlyList<RingQuestion> questions)
    {
        Level = level;
        Seed = seed;
        Questions = questions;
        _cuts = [.. questions.Select(_ => new List<double>())];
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

    /// <summary>Where the notch ended (at the cut's gain if it hit, otherwise at 0 dB).</summary>
    public ProcessorSpec? NotchAt(int index) => _notches[index];

    /// <summary>The frequencies cut for a question, in order; the last one hit if the ring was pulled. A copy.</summary>
    public IReadOnlyList<double> CutsAt(int index) => [.. _cuts[index]];

    public RingOutScore? ScoreAt(int index) => _scores[index];

    /// <summary>Cuts left for the current question.</summary>
    public int CutsLeft => IsFinished ? 0 : RingOutLevel.MaxMisses - MissesAt(CurrentIndex);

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
            questions.Add(new RingQuestion(i, hz, delay, NotchStart(level, hz, random)));
        }

        return new RingOutSession(level, seed, questions);
    }

    /// <summary>
    /// Commits a cut at <paramref name="notchHz"/>. <paramref name="seconds"/> is the time since the ring
    /// started; a cut before it started (null) can't hit anything and counts as a miss.
    /// </summary>
    public RingCut Cut(double notchHz, double? seconds)
    {
        if (IsFinished)
        {
            throw new InvalidOperationException("The session is finished.");
        }

        var index = CurrentIndex;
        if (_scores[index] is not null)
        {
            throw new InvalidOperationException("This ring is already answered.");
        }

        var ring = Current.FrequencyHz;
        _cuts[index].Add(notchHz);
        if (seconds is { } s && Level.Hits(notchHz, ring))
        {
            _notches[index] = Notch(Level, notchHz, RingOutLevel.NotchGainDb);
            // Every cut before this one missed.
            _scores[index] = RingOutScore.For(pulled: true, s, Math.Log2(notchHz / ring), _cuts[index].Count - 1);
            return RingCut.Hit;
        }

        if (MissesAt(index) < RingOutLevel.MaxMisses)
        {
            return RingCut.Miss;
        }

        Miss(notchHz);
        return RingCut.Out;
    }

    /// <summary>Ends the current ring as missed: given up, or nobody pulled it in time.</summary>
    public RingOutScore Miss(double notchHz)
    {
        if (IsFinished)
        {
            throw new InvalidOperationException("The session is finished.");
        }

        var index = CurrentIndex;
        if (_scores[index] is { } existing)
        {
            return existing;
        }

        _notches[index] = Notch(Level, notchHz, 0);
        var score = RingOutScore.For(pulled: false, null, Math.Log2(notchHz / Current.FrequencyHz), MissesAt(index));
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

    /// <summary>The level's notch at <paramref name="hz"/>, at <paramref name="gainDb"/> (0 while choosing).</summary>
    public static ProcessorSpec Notch(RingOutLevel level, double hz, double gainDb)
    {
        ArgumentNullException.ThrowIfNull(level);
        return new ProcessorSpec(FilterKind.Peaking, hz, gainDb, level.NotchQ);
    }

    private int MissesAt(int index)
    {
        var cuts = _cuts[index].Count;
        return _scores[index] is { Pulled: true } ? cuts - 1 : cuts;
    }

    /// <summary>The notch starts at 0 dB at a random frequency at least two octaves from the ring, so where it starts says nothing about the ring.</summary>
    private static ProcessorSpec NotchStart(RingOutLevel level, double ringHz, SeededRandom random) =>
        Notch(level, FrequencyDraw.LogUniformAvoiding(random, 60, 12000, [ringHz], 2), 0);
}
