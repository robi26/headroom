using Headroom.Core.Frequencies;
using Headroom.Core.Training;

namespace Headroom.Core.Tests;

public class ScoringTests
{
    private static readonly IReadOnlyList<OctaveBand> Bands = OctaveBands.Iso;

    private static readonly ExerciseLevel Octaves = ExerciseCatalog.Level(ExerciseKind.FrequencyRecognition, 3);
    private static readonly ExerciseLevel WithCuts = ExerciseCatalog.Level(ExerciseKind.EqBandId, 3);

    /// <summary>2 kHz: index 6 of the ISO octave bands.</summary>
    private static Question At2k(GainDirection? direction = null) =>
        new(direction is null ? ExerciseKind.FrequencyRecognition : ExerciseKind.EqBandId, 0, 6, 2000, direction, direction == GainDirection.Cut ? -12 : 12);

    [Fact]
    public void The_exact_band_gets_full_points()
    {
        var score = Scoring.Score(Octaves, Bands, At2k(), new Answer(6));

        Assert.Equal((10, 10, Verdict.Correct, 0), (score.Points, score.MaxPoints, score.Verdict, score.BandStepsOff));
        Assert.Null(score.DirectionCorrect);
    }

    [Theory]
    [InlineData(7, 1, 1.0)]
    [InlineData(5, -1, -1.0)]
    public void A_neighbouring_band_gets_half(int answer, int steps, double octaves)
    {
        var score = Scoring.Score(Octaves, Bands, At2k(), new Answer(answer));

        Assert.Equal((5, Verdict.Close, steps), (score.Points, score.Verdict, score.BandStepsOff));
        Assert.Equal(octaves, score.OctavesOff, 6);
    }

    [Fact]
    public void Two_bands_off_gets_nothing()
    {
        var score = Scoring.Score(Octaves, Bands, At2k(), new Answer(8));

        Assert.Equal((0, Verdict.Wrong, 2), (score.Points, score.Verdict, score.BandStepsOff));
    }

    [Fact]
    public void Without_partial_credit_a_neighbour_is_wrong()
    {
        var level = ExerciseCatalog.Level(ExerciseKind.FrequencyRecognition, 1);
        var question = new Question(ExerciseKind.FrequencyRecognition, 0, 1, 1000);

        var score = Scoring.Score(level, level.Bands, question, new Answer(2));

        Assert.Equal((0, Verdict.Wrong), (score.Points, score.Verdict));
        Assert.Equal(2.0, score.OctavesOff, 6);
    }

    [Fact]
    public void Naming_the_direction_adds_a_bonus_on_levels_with_cuts()
    {
        var score = Scoring.Score(WithCuts, Bands, At2k(GainDirection.Boost), new Answer(7, GainDirection.Boost));

        Assert.Equal((5, 2, 7, 12), (score.BandPoints, score.DirectionPoints, score.Points, score.MaxPoints));
        Assert.True(score.DirectionCorrect);
        Assert.Equal(Verdict.Close, score.Verdict);
    }

    [Fact]
    public void The_right_band_with_the_wrong_direction_is_close_not_correct()
    {
        var score = Scoring.Score(WithCuts, Bands, At2k(GainDirection.Cut), new Answer(6, GainDirection.Boost));

        Assert.Equal((10, Verdict.Close), (score.Points, score.Verdict));
        Assert.False(score.DirectionCorrect);
    }

    [Fact]
    public void A_wrong_band_with_the_right_direction_is_still_wrong()
    {
        var score = Scoring.Score(WithCuts, Bands, At2k(GainDirection.Cut), new Answer(1, GainDirection.Cut));

        Assert.Equal((2, Verdict.Wrong), (score.Points, score.Verdict));
    }

    [Fact]
    public void Boost_only_levels_do_not_score_the_direction()
    {
        var level = ExerciseCatalog.Level(ExerciseKind.EqBandId, 2);

        var score = Scoring.Score(level, Bands, At2k(GainDirection.Boost), new Answer(6));

        Assert.Equal((10, 10, Verdict.Correct), (score.Points, score.MaxPoints, score.Verdict));
        Assert.Null(score.DirectionCorrect);
    }

    [Fact]
    public void Point_values_come_from_the_rules()
    {
        var rules = new ScoringRules(ExactBand: 4, NeighbourBand: 1, Direction: 3);

        var score = Scoring.Score(WithCuts, Bands, At2k(GainDirection.Boost), new Answer(5, GainDirection.Boost), rules);

        Assert.Equal((4, 7), (score.Points, score.MaxPoints));
    }

    [Fact]
    public void An_answer_outside_the_bands_is_rejected()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => Scoring.Score(Octaves, Bands, At2k(), new Answer(10)));
    }
}
