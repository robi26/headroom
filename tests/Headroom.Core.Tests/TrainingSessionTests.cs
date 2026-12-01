using Headroom.Core.Audio;
using Headroom.Core.Training;

namespace Headroom.Core.Tests;

public class TrainingSessionTests
{
    private static readonly ExerciseLevel EqWithCuts = ExerciseCatalog.Level(ExerciseKind.EqBandId, 3);

    [Fact]
    public void The_same_seed_gives_the_same_questions()
    {
        var a = TrainingSession.Create(EqWithCuts, 31.5, seed: 42);
        var b = TrainingSession.Create(EqWithCuts, 31.5, seed: 42);
        var c = TrainingSession.Create(EqWithCuts, 31.5, seed: 43);

        Assert.Equal(a.Questions, b.Questions);
        Assert.NotEqual(a.Questions, c.Questions);
    }

    [Theory]
    [InlineData(1u)]
    [InlineData(7u)]
    [InlineData(123456u)]
    public void A_band_never_comes_twice_in_a_row(uint seed)
    {
        var session = TrainingSession.Create(ExerciseCatalog.Level(ExerciseKind.FrequencyRecognition, 1), 31.5, seed, questionCount: 50);

        Assert.All(session.Questions.Zip(session.Questions.Skip(1)), pair => Assert.NotEqual(pair.First.BandIndex, pair.Second.BandIndex));
    }

    [Fact]
    public void Questions_use_every_band_and_only_the_bands_of_the_level()
    {
        var level = ExerciseCatalog.Level(ExerciseKind.EqBandId, 2);
        var session = TrainingSession.Create(level, 31.5, seed: 5, questionCount: 200);

        Assert.Equal(level.Bands.Select(b => b.CenterHz).Order(), session.Questions.Select(q => q.FrequencyHz).Distinct().Order());
        Assert.All(session.Questions, q => Assert.Equal(session.AnswerBands[q.BandIndex].CenterHz, q.FrequencyHz));
    }

    [Fact]
    public void Small_speakers_get_no_questions_below_what_they_can_play()
    {
        var session = TrainingSession.Create(ExerciseCatalog.Level(ExerciseKind.EqBandId, 2), lowestUsableHz: 125, seed: 9, questionCount: 100);

        Assert.Equal(125, session.AnswerBands[0].CenterHz);
        Assert.All(session.Questions, q => Assert.True(q.FrequencyHz >= 125));
    }

    [Fact]
    public void Boost_only_levels_never_cut_and_levels_with_cuts_have_both()
    {
        var boosts = TrainingSession.Create(ExerciseCatalog.Level(ExerciseKind.EqBandId, 2), 31.5, seed: 3, questionCount: 100);
        var both = TrainingSession.Create(EqWithCuts, 31.5, seed: 3, questionCount: 100);

        Assert.All(boosts.Questions, q => Assert.Equal((GainDirection.Boost, 12.0), (q.Direction!.Value, q.GainDb)));
        Assert.Contains(both.Questions, q => q is { Direction: GainDirection.Cut, GainDb: -12 });
        Assert.Contains(both.Questions, q => q is { Direction: GainDirection.Boost, GainDb: 12 });
    }

    [Fact]
    public void An_eq_question_plays_pink_noise_with_one_bell_on_path_b()
    {
        var question = TrainingSession.Create(EqWithCuts, 31.5, seed: 1).Current;

        Assert.Equal(SourceSpec.PinkNoise, question.Source);
        var bell = Assert.Single(question.Chain);
        Assert.Equal(new ProcessorSpec(FilterKind.Peaking, question.FrequencyHz, question.GainDb, 1.41), bell);
        Assert.Equal(MonitorPath.B, question.StartPath);
    }

    [Fact]
    public void A_frequency_question_plays_a_sine_without_a_chain()
    {
        var question = TrainingSession.Create(ExerciseCatalog.Level(ExerciseKind.FrequencyRecognition, 2), 31.5, seed: 1).Current;

        Assert.Equal(SourceSpec.Sine(question.FrequencyHz), question.Source);
        Assert.Empty(question.Chain);
        Assert.Equal(MonitorPath.A, question.StartPath);
    }

    [Fact]
    public void A_session_runs_through_its_questions_and_adds_up_the_points()
    {
        var session = TrainingSession.Create(ExerciseCatalog.Level(ExerciseKind.FrequencyRecognition, 2), 31.5, seed: 11, questionCount: 3);

        Assert.Throws<InvalidOperationException>(() => session.Next());
        session.Answer(new Answer(session.Current.BandIndex));
        Assert.True(session.IsCurrentAnswered);
        Assert.True(session.Next());
        session.Answer(new Answer(session.Current.BandIndex == 0 ? 1 : session.Current.BandIndex - 1));
        Assert.True(session.Next());
        session.Answer(new Answer(session.Current.BandIndex));

        Assert.False(session.Next());
        Assert.True(session.IsFinished);
        Assert.Equal((25, 30, 3), (session.Points, session.MaxPoints, session.AnsweredCount));
        Assert.Throws<InvalidOperationException>(() => session.Current);
    }

    [Fact]
    public void A_question_is_scored_once()
    {
        var session = TrainingSession.Create(EqWithCuts, 31.5, seed: 2);
        var right = session.Answer(new Answer(session.Current.BandIndex, session.Current.Direction));

        var again = session.Answer(new Answer((session.Current.BandIndex + 3) % session.AnswerBands.Count));

        Assert.Same(right, again);
        Assert.Equal(12, session.Points);
    }

    [Fact]
    public void A_level_needs_at_least_two_bands_on_the_device()
    {
        Assert.Throws<ArgumentException>(() => TrainingSession.Create(ExerciseCatalog.Level(ExerciseKind.EqBandId, 1), 2000, seed: 1));
    }

    [Fact]
    public void A_result_record_holds_question_answer_and_points()
    {
        var session = TrainingSession.Create(EqWithCuts, 31.5, seed: 8);
        var question = session.Current;
        session.Answer(new Answer(question.BandIndex, GainDirection.Boost));
        var now = DateTimeOffset.UnixEpoch;
        var sessionId = Guid.NewGuid();

        var record = ResultRecord.From(sessionId, session, 0, now);

        Assert.Equal(sessionId, record.SessionId);
        Assert.Equal((question.FrequencyHz, question.GainDb, question.FrequencyHz), (record.FrequencyHz, record.GainDb, record.AnswerHz));
        Assert.Equal(question.Direction == GainDirection.Boost, record.DirectionCorrect);
        Assert.Equal((now, now), (record.CreatedAt, record.UpdatedAt));
        Assert.NotEqual(Guid.Empty, record.Id);
    }
}
