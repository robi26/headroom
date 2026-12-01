using Headroom.Core.Audio;
using Headroom.Core.Eq;
using Headroom.Core.Frequencies;

namespace Headroom.Core.Training;

/// <summary>One correction question: the hidden EQ on path B, and the EQ the user starts with.</summary>
/// <param name="Index">0-based position in the session.</param>
/// <param name="Hidden">The EQ that changed the sound.</param>
/// <param name="Start">The user's EQ when the question opens: one band per hidden band, same filter types.</param>
public sealed record CorrectionQuestion(int Index, IReadOnlyList<ProcessorSpec> Hidden, IReadOnlyList<ProcessorSpec> Start);

/// <summary>How well an answer undid the hidden EQ.</summary>
/// <param name="RemainingDb">RMS of hidden + user curve in dB (ADR-0007): 0 is a perfect correction.</param>
/// <param name="HiddenDb">RMS of the hidden curve alone: what doing nothing would leave.</param>
/// <param name="Points">Points for this question.</param>
/// <param name="MaxPoints">Most points a question gives.</param>
public sealed record CorrectionScore(double RemainingDb, double HiddenDb, int Points, int MaxPoints)
{
    public const int Max = 10;

    /// <summary>Share of the error removed: 1 is perfect, 0 is no better than doing nothing, negative is worse.</summary>
    public double Improvement => HiddenDb <= 0 ? 1 : 1 - (RemainingDb / HiddenDb);

    public Verdict Verdict => Points >= 8 ? Verdict.Correct : Points >= 5 ? Verdict.Close : Verdict.Wrong;

    public static CorrectionScore For(IReadOnlyList<ProcessorSpec> hidden, IReadOnlyList<ProcessorSpec> user)
    {
        ArgumentNullException.ThrowIfNull(hidden);
        ArgumentNullException.ThrowIfNull(user);
        var hiddenDb = EqCurve.RmsDb(hidden);
        var remainingDb = EqCurve.RmsDb([.. hidden, .. user]);
        var improvement = hiddenDb <= 0 ? 1 : 1 - (remainingDb / hiddenDb);
        var points = (int)Math.Round(Max * Math.Clamp(improvement, 0, 1), MidpointRounding.AwayFromZero);
        return new CorrectionScore(remainingDb, hiddenDb, points, Max);
    }
}

/// <summary>
/// A session of EQ correction questions (ADR-0007). Path A plays the original; path B plays the
/// hidden EQ followed by the user's EQ. Questions are drawn up front from the seed.
/// </summary>
public sealed class CorrectionSession : ISessionProgress
{
    /// <summary>Q values of hidden bells when Q has to be found: 2, 1, 1/2 and 1/3 octave wide.</summary>
    private static readonly double[] BellQs = [0.67, 1.41, 2.87, 4.32];

    private readonly IReadOnlyList<ProcessorSpec>?[] _answers;
    private readonly CorrectionScore?[] _scores;

    private CorrectionSession(CorrectionLevel level, uint seed, double lowHz, double highHz, IReadOnlyList<CorrectionQuestion> questions)
    {
        Level = level;
        Seed = seed;
        LowHz = lowHz;
        HighHz = highHz;
        Questions = questions;
        _answers = new IReadOnlyList<ProcessorSpec>?[questions.Count];
        _scores = new CorrectionScore?[questions.Count];
    }

    public CorrectionLevel Level { get; }

    public uint Seed { get; }

    /// <summary>Range the hidden bells were drawn from.</summary>
    public double LowHz { get; }

    public double HighHz { get; }

    public IReadOnlyList<CorrectionQuestion> Questions { get; }

    public ExerciseKind Kind => ExerciseKind.EqCorrection;

    public int LevelNumber => Level.Number;

    public int QuestionCount => Questions.Count;

    public int CurrentIndex { get; private set; }

    public bool IsFinished => CurrentIndex >= Questions.Count;

    public CorrectionQuestion Current => IsFinished
        ? throw new InvalidOperationException("The session is finished.")
        : Questions[CurrentIndex];

    public bool IsCurrentAnswered => !IsFinished && _scores[CurrentIndex] is not null;

    public int Points => _scores.Sum(s => s?.Points ?? 0);

    public int MaxPoints => _scores.Sum(s => s?.MaxPoints ?? 0);

    public int AnsweredCount => _scores.Count(s => s is not null);

    public IReadOnlyList<ProcessorSpec>? AnswerAt(int index) => _answers[index];

    public CorrectionScore? ScoreAt(int index) => _scores[index];

    public static CorrectionSession Create(CorrectionLevel level, double lowHz, double highHz, uint seed, int questionCount = CorrectionLevel.QuestionCount)
    {
        ArgumentNullException.ThrowIfNull(level);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(questionCount);
        if (highHz / lowHz < 8)
        {
            throw new ArgumentException("The frequency range must span at least three octaves.", nameof(highHz));
        }

        var random = new SeededRandom(seed);
        var questions = Enumerable.Range(0, questionCount)
            .Select(i => Draw(level, lowHz, highHz, i, random))
            .ToList();
        return new CorrectionSession(level, seed, lowHz, highHz, questions);
    }

    /// <summary>Scores the user's EQ for the current question. A question is answered once.</summary>
    public CorrectionScore Answer(IReadOnlyList<ProcessorSpec> userBands)
    {
        ArgumentNullException.ThrowIfNull(userBands);
        var index = CurrentIndex;
        if (_scores[index] is { } existing)
        {
            return existing;
        }

        var answer = userBands.Select(EqBands.Clamp).ToList();
        var score = CorrectionScore.For(Current.Hidden, answer);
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

    private static CorrectionQuestion Draw(CorrectionLevel level, double lowHz, double highHz, int index, SeededRandom random)
    {
        var hidden = new List<ProcessorSpec>();
        if (level.WithShelf)
        {
            var low = random.NextDouble() < 0.5;
            // Shelf corners well inside the range, so the shelf's plateau is audible on the source.
            var corner = low ? LogBetween(random, Math.Max(lowHz * 1.5, 100), 300) : LogBetween(random, 3000, Math.Min(highHz * 0.8, 8000));
            hidden.Add(new ProcessorSpec(low ? FilterKind.LowShelf : FilterKind.HighShelf, EqBands.RoundFrequency(corner), Gain(level, random), 0.71));
        }

        var bells = level.TwoBells ? 2 : 1;
        for (var b = 0; b < bells; b++)
        {
            double hz;
            var attempts = 0;
            do
            {
                // Bells stay a third of an octave inside the range, so their whole peak is on the source.
                hz = LogBetween(random, lowHz * 1.26, highHz / 1.26);
            }
            while (++attempts < 50 && hidden.Any(h => FrequencyMath.OctaveDistance(h.FrequencyHz, hz) < 2));

            var q = level.FindQ ? BellQs[random.Next(BellQs.Length)] : ExerciseLevel.BellQ;
            hidden.Add(new ProcessorSpec(FilterKind.Peaking, EqBands.RoundFrequency(hz), Gain(level, random), q));
        }

        var start = hidden.Select(h => StartBand(level, h, lowHz, highHz)).ToList();
        return new CorrectionQuestion(index, hidden, start);
    }

    /// <summary>
    /// The user's band for one hidden band: same filter type, a neutral frequency at least two
    /// octaves away, and gain and Q preset where the level doesn't ask for them.
    /// </summary>
    private static ProcessorSpec StartBand(CorrectionLevel level, ProcessorSpec hidden, double lowHz, double highHz)
    {
        var middle = Math.Sqrt(lowHz * highHz);
        var hz = hidden.Kind switch
        {
            FilterKind.LowShelf => Math.Min(highHz / 4, hidden.FrequencyHz * 4),
            FilterKind.HighShelf => Math.Max(lowHz * 4, hidden.FrequencyHz / 4),
            _ when FrequencyMath.OctaveDistance(middle, hidden.FrequencyHz) >= 2 => middle,
            _ => hidden.FrequencyHz < middle ? Math.Min(highHz, hidden.FrequencyHz * 4) : Math.Max(lowHz, hidden.FrequencyHz / 4),
        };
        return hidden with
        {
            FrequencyHz = EqBands.RoundFrequency(hz),
            GainDb = level.FindGain ? 0 : -hidden.GainDb,
            Q = level.FindQ ? ExerciseLevel.BellQ : hidden.Q,
        };
    }

    private static double Gain(CorrectionLevel level, SeededRandom random)
    {
        var size = Math.Round(level.MinGainDb + (random.NextDouble() * (level.MaxGainDb - level.MinGainDb)));
        return random.NextDouble() < 0.5 ? -size : size;
    }

    private static double LogBetween(SeededRandom random, double lowHz, double highHz) =>
        lowHz * Math.Pow(highHz / lowHz, random.NextDouble());
}
