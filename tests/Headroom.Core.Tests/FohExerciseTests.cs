using Headroom.Core.Audio;
using Headroom.Core.Frequencies;
using Headroom.Core.Training;

namespace Headroom.Core.Tests;

public class FohExerciseTests
{
    // ------------------------------------------------------------ high-pass filters

    [Theory]
    [InlineData(FilterKind.HighPass, 100, 100, -3.0)]
    [InlineData(FilterKind.HighPass, 100, 50, -12.3)]
    [InlineData(FilterKind.HighPass, 100, 1000, 0.0)]
    [InlineData(FilterKind.HighPass24, 100, 100, -3.0)]
    [InlineData(FilterKind.HighPass24, 100, 50, -24.1)]
    [InlineData(FilterKind.HighPass24, 100, 1000, 0.0)]
    public void Console_high_passes_are_3_dB_down_at_the_corner_with_their_slope(FilterKind kind, double corner, double atHz, double expectedDb)
    {
        Assert.Equal(expectedDb, EqCurve.ResponseDb([HighPass.Of(kind, corner)], atHz), 0.3);
    }

    [Fact]
    public void A_24_dB_high_pass_has_two_stages_and_others_one()
    {
        Assert.Equal(2, Biquad.Stages(HighPass.Of(FilterKind.HighPass24, 100), 48000).Count);
        Assert.Single(Biquad.Stages(HighPass.Of(FilterKind.HighPass, 100), 48000));
        Assert.Throws<ArgumentException>(() => Biquad.From(HighPass.Of(FilterKind.HighPass24, 100), 48000));
        Assert.Throws<ArgumentException>(() => HighPass.Of(FilterKind.Peaking, 100));
    }

    // ------------------------------------------------------------ ring out

    [Fact]
    public void Rings_stay_in_the_level_range_start_after_a_delay_and_move_an_octave_each_time()
    {
        var level = RingOutCatalog.Level(1);
        var session = RingOutSession.Create(level, 31.5, seed: 4, questionCount: 60);

        Assert.All(session.Questions, q =>
        {
            Assert.InRange(q.FrequencyHz, 250, 4000);
            Assert.InRange(q.DelaySeconds, 1.5, 3.5);
            Assert.True(FrequencyMath.OctaveDistance(q.FrequencyHz, q.NotchStart.FrequencyHz) >= 2);
            Assert.InRange(q.NotchStart.FrequencyHz, 60, 12000);
            Assert.Equal((0.0, level.NotchQ), (q.NotchStart.GainDb, q.NotchStart.Q));
        });
        Assert.All(session.Questions.Zip(session.Questions.Skip(1)), p => Assert.True(FrequencyMath.OctaveDistance(p.First.FrequencyHz, p.Second.FrequencyHz) >= 1));
        Assert.Equal(session.Questions, RingOutSession.Create(level, 31.5, seed: 4, questionCount: 60).Questions);
    }

    [Fact]
    public void The_notch_start_is_random_so_it_says_nothing_about_the_ring()
    {
        var offsets = RingOutSession.Create(RingOutCatalog.Level(3), 31.5, seed: 8, questionCount: 60).Questions
            .Select(q => Math.Round(Math.Log2(q.NotchStart.FrequencyHz / q.FrequencyHz), 2))
            .Distinct()
            .Count();

        Assert.True(offsets > 40, $"only {offsets} different offsets");
    }

    [Fact]
    public void Small_speakers_get_no_rings_below_what_they_play()
    {
        var session = RingOutSession.Create(RingOutCatalog.Level(3), lowestUsableHz: 250, seed: 1, questionCount: 40);

        Assert.All(session.Questions, q => Assert.True(q.FrequencyHz >= 375));
    }

    [Theory]
    [InlineData(1, 1.18, true)]
    [InlineData(1, 1.2, false)]
    [InlineData(2, 1.12, true)]
    [InlineData(2, 1.2, false)]
    [InlineData(4, 1.05, true)]
    [InlineData(4, 1.07, false)]
    public void The_tolerance_narrows_with_the_level(int level, double ratio, bool hits)
    {
        Assert.Equal(hits, RingOutCatalog.Level(level).Hits(1000 * ratio, 1000));
        Assert.Equal(hits, RingOutCatalog.Level(level).Hits(1000 / ratio, 1000));
    }

    [Theory]
    [InlineData(3.0, 0, 10)]
    [InlineData(5.0, 0, 10)]
    [InlineData(6.0, 0, 9)]
    [InlineData(9.0, 0, 8)]
    [InlineData(3.0, 1, 6)]
    [InlineData(3.0, 2, 2)]
    [InlineData(30.0, 2, 1)]
    public void Pulling_fast_and_without_misses_scores_more(double seconds, int misses, int points)
    {
        Assert.Equal(points, RingOutScore.For(pulled: true, seconds, 0, misses).Points);
    }

    [Fact]
    public void Only_a_committed_cut_on_the_ring_pulls_it_and_misses_cost_points()
    {
        var session = RingOutSession.Create(RingOutCatalog.Level(1), 31.5, seed: 2, questionCount: 2);
        var ring = session.Current.FrequencyHz;

        Assert.Equal(RingCut.Miss, session.Cut(ring * 2, seconds: 1));
        Assert.Equal(RingOutLevel.MaxMisses - 1, session.CutsLeft);
        Assert.False(session.IsCurrentAnswered);
        Assert.Equal(RingCut.Hit, session.Cut(ring * 1.1, seconds: 3));

        var score = session.ScoreAt(0)!;
        Assert.Equal((true, 1, 6, Verdict.Close), (score.Pulled, score.Misses, score.Points, score.Verdict));
        Assert.Equal([ring * 2, ring * 1.1], session.CutsAt(0));
        Assert.Equal(RingOutLevel.NotchGainDb, session.NotchAt(0)!.GainDb);
        Assert.Throws<InvalidOperationException>(() => session.Cut(ring, 4));
    }

    [Fact]
    public void A_cut_before_the_ring_started_is_a_miss_even_on_the_right_frequency()
    {
        var session = RingOutSession.Create(RingOutCatalog.Level(1), 31.5, seed: 3, questionCount: 1);

        Assert.Equal(RingCut.Miss, session.Cut(session.Current.FrequencyHz, seconds: null));
    }

    [Fact]
    public void After_the_last_miss_the_ring_counts_as_missed()
    {
        var session = RingOutSession.Create(RingOutCatalog.Level(1), 31.5, seed: 5, questionCount: 1);
        var far = session.Current.FrequencyHz * 3;

        Assert.Equal(RingCut.Miss, session.Cut(far, 1));
        Assert.Equal(RingCut.Miss, session.Cut(far, 2));
        Assert.Equal(RingCut.Out, session.Cut(far, 3));

        var score = session.ScoreAt(0)!;
        Assert.Equal((false, 3, 0, Verdict.Wrong), (score.Pulled, score.Misses, score.Points, score.Verdict));
        Assert.Equal(0, session.NotchAt(0)!.GainDb);
    }

    [Fact]
    public void Giving_up_scores_nothing_and_keeps_the_cuts_made()
    {
        var session = RingOutSession.Create(RingOutCatalog.Level(2), 31.5, seed: 6, questionCount: 1);
        session.Cut(session.Current.FrequencyHz * 2, 1);

        var score = session.Miss(session.Current.FrequencyHz * 1.5);

        Assert.Equal((false, 1, 0), (score.Pulled, score.Misses, score.Points));
        Assert.Same(score, session.Miss(1000));
    }

    // ------------------------------------------------------------ high-pass exercise

    [Fact]
    public void Hidden_high_passes_have_the_level_slope_and_the_user_starts_at_the_bottom()
    {
        var level = HighPassCatalog.Level(2);
        var session = HighPassSession.Create(level, 31.5, seed: 9, questionCount: 50);

        Assert.All(session.Questions, q =>
        {
            Assert.Equal((FilterKind.HighPass, FilterKind.HighPass), (q.Hidden.Kind, q.Start.Kind));
            Assert.InRange(q.Hidden.FrequencyHz, 50, 400);
            Assert.Equal(HighPassLevel.StartHz, q.Start.FrequencyHz);
        });
    }

    [Fact]
    public void Small_speakers_raise_the_lowest_hidden_corner()
    {
        var session = HighPassSession.Create(HighPassCatalog.Level(1), lowestUsableHz: 125, seed: 3, questionCount: 40);

        Assert.All(session.Questions, q => Assert.InRange(q.Hidden.FrequencyHz, 125, 400));
    }

    [Theory]
    [InlineData(1, 100, 100, 10)]
    [InlineData(1, 100, 110, 10)]
    [InlineData(1, 100, 125, 5)]
    [InlineData(1, 100, 141, 0)]
    [InlineData(1, 100, 50, 0)]
    [InlineData(3, 100, 105, 10)]
    [InlineData(3, 100, 110, 8)]
    [InlineData(3, 100, 126, 0)]
    public void High_pass_points_fall_with_the_octave_error(int levelNumber, double hidden, double user, int points)
    {
        var level = HighPassCatalog.Level(levelNumber);

        var score = HighPassScore.For(level, HighPass.Of(level.Kind, hidden), HighPass.Of(level.Kind, user));

        Assert.Equal(points, score.Points);
    }

    [Fact]
    public void The_answer_keeps_the_level_slope()
    {
        var session = HighPassSession.Create(HighPassCatalog.Level(1), 31.5, seed: 1, questionCount: 1);

        session.Answer(new ProcessorSpec(FilterKind.HighPass, session.Current.Hidden.FrequencyHz, 0, 0.71));

        Assert.Equal(FilterKind.HighPass24, session.AnswerAt(0)!.Kind);
        Assert.Equal(10, session.Points);
    }
}
