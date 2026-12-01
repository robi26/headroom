using Headroom.Core.Audio;
using Headroom.Core.Frequencies;
using Headroom.Core.Training;

namespace Headroom.Core.Tests;

public class CorrectionSessionTests
{
    private static ProcessorSpec Bell(double hz, double gainDb, double q = 1.41) => new(FilterKind.Peaking, hz, gainDb, q);

    private static CorrectionSession Create(int level, uint seed = 1, double low = 50, double high = 10000, int count = 5) =>
        CorrectionSession.Create(CorrectionCatalog.Level(level), low, high, seed, count);

    [Fact]
    public void The_same_seed_gives_the_same_hidden_eqs()
    {
        Assert.Equal(Create(4, seed: 7).Questions.Select(q => q.Hidden), Create(4, seed: 7).Questions.Select(q => q.Hidden), new SequenceComparer());
        Assert.NotEqual(Create(4, seed: 7).Questions[0].Hidden, Create(4, seed: 8).Questions[0].Hidden);
    }

    [Fact]
    public void Level_1_presets_gain_and_q_so_only_the_frequency_is_left()
    {
        foreach (var q in Create(1, count: 50).Questions)
        {
            var hidden = Assert.Single(q.Hidden);
            var start = Assert.Single(q.Start);
            Assert.Equal(9, Math.Abs(hidden.GainDb));
            Assert.Equal((-hidden.GainDb, hidden.Q), (start.GainDb, start.Q));
            Assert.True(FrequencyMath.OctaveDistance(hidden.FrequencyHz, start.FrequencyHz) >= 1.9, $"{hidden.FrequencyHz} vs {start.FrequencyHz}");
        }
    }

    [Fact]
    public void Later_levels_leave_gain_and_q_to_the_user_and_vary_them()
    {
        var questions = Create(3, count: 60).Questions;

        Assert.All(questions, q => Assert.Equal((0.0, 1.41), (q.Start[0].GainDb, q.Start[0].Q)));
        Assert.All(questions, q => Assert.InRange(Math.Abs(q.Hidden[0].GainDb), 6, 12));
        Assert.True(questions.Select(q => q.Hidden[0].Q).Distinct().Count() > 2);
        Assert.Contains(questions, q => q.Hidden[0].GainDb < 0);
        Assert.Contains(questions, q => q.Hidden[0].GainDb > 0);
    }

    [Fact]
    public void Hidden_bells_stay_inside_the_range_and_two_bells_are_two_octaves_apart()
    {
        var questions = Create(4, low: 125, high: 8000, count: 60).Questions;

        Assert.All(questions, q =>
        {
            Assert.Equal(2, q.Hidden.Count);
            Assert.All(q.Hidden, h => Assert.InRange(h.FrequencyHz, 125, 8000));
            Assert.True(FrequencyMath.OctaveDistance(q.Hidden[0].FrequencyHz, q.Hidden[1].FrequencyHz) >= 2);
        });
    }

    [Fact]
    public void The_shelf_level_gives_a_shelf_of_the_same_type_to_start_with()
    {
        var questions = Create(5, count: 40).Questions;

        Assert.All(questions, q =>
        {
            Assert.Equal([q.Hidden[0].Kind, FilterKind.Peaking], q.Start.Select(s => s.Kind));
            Assert.NotEqual(FilterKind.Peaking, q.Hidden[0].Kind);
        });
        Assert.Contains(questions, q => q.Hidden[0].Kind == FilterKind.LowShelf);
        Assert.Contains(questions, q => q.Hidden[0].Kind == FilterKind.HighShelf);
    }

    [Fact]
    public void A_perfect_correction_gets_full_points_and_doing_nothing_none()
    {
        var hidden = new[] { Bell(1000, 9) };

        var perfect = CorrectionScore.For(hidden, [Bell(1000, -9)]);
        var nothing = CorrectionScore.For(hidden, [Bell(1000, 0)]);

        Assert.Equal((10, Verdict.Correct), (perfect.Points, perfect.Verdict));
        Assert.True(perfect.RemainingDb < 0.01);
        Assert.Equal((0, Verdict.Wrong), (nothing.Points, nothing.Verdict));
        Assert.Equal(nothing.HiddenDb, nothing.RemainingDb, 6);
    }

    [Fact]
    public void Close_corrections_get_partial_points_and_making_it_worse_gets_none()
    {
        var hidden = new[] { Bell(1000, 9) };

        var thirdOctaveOff = CorrectionScore.For(hidden, [Bell(1260, -9)]);
        var octaveOff = CorrectionScore.For(hidden, [Bell(2000, -9)]);
        var wrongDirection = CorrectionScore.For(hidden, [Bell(1000, 9)]);

        // A third of an octave off leaves an S-shaped error of about ±5 dB: close, not done.
        Assert.Equal(Verdict.Close, thirdOctaveOff.Verdict);
        Assert.True(CorrectionScore.For(hidden, [Bell(1090, -9)]).Points >= 8, "a twelfth of an octave off is a good correction");
        Assert.True(octaveOff.Points < thirdOctaveOff.Points);
        Assert.Equal(0, wrongDirection.Points);
        Assert.True(wrongDirection.Improvement < 0);
    }

    [Fact]
    public void A_session_scores_once_per_question_and_adds_up()
    {
        var session = Create(1, count: 2);
        var q = session.Current;

        var score = session.Answer([q.Start[0] with { FrequencyHz = q.Hidden[0].FrequencyHz }]);
        Assert.Same(score, session.Answer(q.Start));
        Assert.True(session.Next());
        session.Answer(session.Current.Start);

        Assert.False(session.Next());
        Assert.Equal((10, 20, 2), (session.Points, session.MaxPoints, session.AnsweredCount));
    }

    [Fact]
    public void A_range_narrower_than_three_octaves_is_rejected()
    {
        Assert.Throws<ArgumentException>(() => Create(1, low: 1000, high: 4000));
    }

    [Fact]
    public void Own_tracks_keep_to_the_middle_and_small_speakers_raise_the_bottom()
    {
        Assert.Equal((125.0, 8000.0), CorrectionCatalog.Range(ownTrack: true, lowestUsableHz: 31.5));
        Assert.Equal((50.0, 10000.0), CorrectionCatalog.Range(ownTrack: false, lowestUsableHz: 31.5));
        Assert.Equal((250.0, 10000.0), CorrectionCatalog.Range(ownTrack: false, lowestUsableHz: 250));
    }

    [Fact]
    public void The_curve_rms_is_zero_when_flat_and_counts_every_octave_equally()
    {
        Assert.Equal(0, EqCurve.RmsDb([]));
        Assert.Equal(0, EqCurve.RmsDb([Bell(1000, 0)]), 9);
        // The same bell an octave apart covers the same share of a log axis.
        Assert.Equal(EqCurve.RmsDb([Bell(500, 6)]), EqCurve.RmsDb([Bell(1000, 6)]), 2);
    }

    [Fact]
    public void The_start_frequency_is_random_so_it_says_nothing_about_the_answer()
    {
        var ratios = Enumerable.Range(1, 40)
            .SelectMany(seed => Create(1, seed: (uint)seed).Questions)
            .Select(q => Math.Round(Math.Log2(q.Start[0].FrequencyHz / q.Hidden[0].FrequencyHz), 2))
            .Distinct()
            .Count();

        Assert.True(ratios > 50, $"only {ratios} different start offsets");
    }

    [Theory]
    [InlineData(250.0, 10000.0)]
    [InlineData(125.0, 8000.0)]
    [InlineData(50.0, 10000.0)]
    public void Two_bells_are_always_two_octaves_apart_and_starts_two_octaves_from_theirs(double low, double high)
    {
        for (uint seed = 1; seed <= 300; seed++)
        {
            foreach (var q in Create(4, seed, low, high, count: 5).Questions)
            {
                Assert.True(FrequencyMath.OctaveDistance(q.Hidden[0].FrequencyHz, q.Hidden[1].FrequencyHz) >= 2, $"seed {seed}: {q.Hidden[0].FrequencyHz} / {q.Hidden[1].FrequencyHz}");
                Assert.All(q.Hidden.Zip(q.Start), p => Assert.True(FrequencyMath.OctaveDistance(p.First.FrequencyHz, p.Second.FrequencyHz) >= 2));
            }
        }
    }

    private sealed class SequenceComparer : IEqualityComparer<IReadOnlyList<ProcessorSpec>>
    {
        public bool Equals(IReadOnlyList<ProcessorSpec>? x, IReadOnlyList<ProcessorSpec>? y) =>
            x is not null && y is not null && x.SequenceEqual(y);

        public int GetHashCode(IReadOnlyList<ProcessorSpec> obj) => obj.Count;
    }
}
