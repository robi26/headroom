namespace Headroom.Core.Training;

/// <summary>Point values (ADR-0007: tuning, not architecture).</summary>
/// <param name="ExactBand">The right band.</param>
/// <param name="NeighbourBand">One band off, on levels with partial credit.</param>
/// <param name="Direction">Bonus for naming boost or cut correctly, on levels that ask for it.</param>
public sealed record ScoringRules(int ExactBand = 10, int NeighbourBand = 5, int Direction = 2)
{
    public static ScoringRules Default { get; } = new();
}

public enum Verdict
{
    Correct,

    /// <summary>Points for the band: a neighbouring band, or the right band with the wrong direction.</summary>
    Close,

    Wrong,
}

/// <summary>Points for one answer, with the parts the result screen explains.</summary>
/// <param name="BandStepsOff">Answer minus truth in answer bands: +1 is one band too high.</param>
/// <param name="OctavesOff">Answer minus truth in octaves (log2), for "one octave too high".</param>
/// <param name="BandPoints">Points for the band.</param>
/// <param name="DirectionCorrect">Null when the level does not ask for the direction.</param>
/// <param name="DirectionPoints">Points for the direction.</param>
/// <param name="MaxPoints">Most points this question could give.</param>
public sealed record QuestionScore(
    int BandStepsOff,
    double OctavesOff,
    int BandPoints,
    bool? DirectionCorrect,
    int DirectionPoints,
    int MaxPoints)
{
    public int Points => BandPoints + DirectionPoints;

    public Verdict Verdict =>
        BandStepsOff == 0 && DirectionCorrect != false ? Verdict.Correct
        : BandPoints > 0 ? Verdict.Close
        : Verdict.Wrong;
}

/// <summary>Scores answers (ADR-0007). Errors are counted in answer bands, which sit on a log scale.</summary>
public static class Scoring
{
    public static QuestionScore Score(
        ExerciseLevel level,
        IReadOnlyList<Frequencies.OctaveBand> answerBands,
        Question question,
        Answer answer,
        ScoringRules? rules = null)
    {
        ArgumentNullException.ThrowIfNull(level);
        ArgumentNullException.ThrowIfNull(answerBands);
        ArgumentNullException.ThrowIfNull(question);
        ArgumentNullException.ThrowIfNull(answer);
        ArgumentOutOfRangeException.ThrowIfNegative(answer.BandIndex);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(answer.BandIndex, answerBands.Count);
        rules ??= ScoringRules.Default;

        var stepsOff = answer.BandIndex - question.BandIndex;
        var octavesOff = Math.Log2(answerBands[answer.BandIndex].CenterHz / question.FrequencyHz);
        var bandPoints = stepsOff == 0 ? rules.ExactBand
            : Math.Abs(stepsOff) == 1 && level.PartialCredit ? rules.NeighbourBand
            : 0;

        bool? directionCorrect = null;
        var directionPoints = 0;
        var max = rules.ExactBand;
        if (level.WithCuts)
        {
            directionCorrect = answer.Direction is not null && answer.Direction == question.Direction;
            directionPoints = directionCorrect == true ? rules.Direction : 0;
            max += rules.Direction;
        }

        return new QuestionScore(stepsOff, octavesOff, bandPoints, directionCorrect, directionPoints, max);
    }
}
