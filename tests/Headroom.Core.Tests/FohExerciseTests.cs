using Headroom.Core.Audio;
using Headroom.Core.Frequencies;
using Headroom.Core.Training;

namespace Headroom.Core.Tests;

public class FohExerciseTests
{
    private static ProcessorSpec Notch(double hz) => new(FilterKind.Peaking, hz, RingOutLevel.NotchGainDb, RingOutLevel.NotchQ);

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
            Assert.Equal((RingOutLevel.NotchGainDb, RingOutLevel.NotchQ), (q.NotchStart.GainDb, q.NotchStart.Q));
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
    [InlineData(1.0, true)]
    [InlineData(1.04, true)]
    [InlineData(1.1, false)]
    [InlineData(1.5, false)]
    public void A_notch_pulls_the_ring_only_close_to_it(double ratio, bool pulls)
    {
        Assert.Equal(pulls, RingOutSession.Pulls(Notch(1000 * ratio), 1000));
    }

    [Theory]
    [InlineData(3.0, 10)]
    [InlineData(4.0, 10)]
    [InlineData(5.0, 9)]
    [InlineData(8.0, 8)]
    [InlineData(30.0, 3)]
    public void Pulling_fast_scores_more(double seconds, int points)
    {
        Assert.Equal(points, RingOutScore.For(pulled: true, seconds, 0).Points);
    }

    [Fact]
    public void A_missed_ring_scores_nothing_and_a_notch_off_the_ring_does_not_count_as_pulled()
    {
        var session = RingOutSession.Create(RingOutCatalog.Level(1), 31.5, seed: 2, questionCount: 2);
        var ring = session.Current.FrequencyHz;

        var missed = session.Answer(Notch(ring * 2), seconds: 5);
        Assert.Equal((false, 0, Verdict.Wrong), (missed.Pulled, missed.Points, missed.Verdict));
        Assert.Equal(1, missed.OctavesOff, 6);

        session.Next();
        var pulled = session.Answer(Notch(session.Current.FrequencyHz), seconds: 2.5);
        Assert.Equal((true, 10, Verdict.Correct), (pulled.Pulled, pulled.Points, pulled.Verdict));
        Assert.Equal((10, 20), (session.Points, session.MaxPoints));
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
    [InlineData(1, 100, 141, 6)]
    [InlineData(1, 100, 200, 0)]
    [InlineData(1, 100, 50, 0)]
    [InlineData(3, 100, 110, 9)]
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
