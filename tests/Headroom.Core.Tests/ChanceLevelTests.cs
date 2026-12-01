using Headroom.Core.Audio;
using Headroom.Core.Training;

namespace Headroom.Core.Tests;

/// <summary>
/// Design guard: strategies that never listen must score little. Each test plays many sessions with a
/// fixed answer (the best simple one for that exercise) and checks the share of points it gets.
/// </summary>
public class ChanceLevelTests
{
    private const int Sessions = 300;

    /// <summary>
    /// What a blind strategy may earn: clearly below what someone who hears gets. Measured 2026-12-01
    /// (300 sessions each): high-pass 24 / 24 / 15 %, ring out 22 / 15 / 11 / 6 %, EQ correction
    /// 12 % then 0 %; multiple choice: frequency 33 / 29 / 20 %, EQ boost/cut 33 / 20 / 25 / 25 %.
    /// The thinnest margins are high-pass 1-2 and ring out 1: retune those deliberately.
    /// </summary>
    private const double Ceiling = 0.25;

    public static TheoryData<ExerciseKind, int> BandLevels()
    {
        var data = new TheoryData<ExerciseKind, int>();
        foreach (var kind in ExerciseCatalog.Kinds)
        {
            foreach (var level in ExerciseCatalog.Levels(kind))
            {
                data.Add(kind, level.Number);
            }
        }

        return data;
    }

    [Theory]
    [MemberData(nameof(BandLevels))]
    public void Always_the_middle_band_scores_little(ExerciseKind kind, int number)
    {
        var level = ExerciseCatalog.Level(kind, number);
        var (points, max) = (0, 0);
        for (uint seed = 1; seed <= Sessions; seed++)
        {
            var session = TrainingSession.Create(level, 31.5, seed);
            while (!session.IsFinished)
            {
                session.Answer(new Answer(session.AnswerBands.Count / 2, level.WithCuts ? GainDirection.Boost : null));
                session.Next();
            }

            (points, max) = (points + session.Points, max + session.MaxPoints);
        }

        // Multiple choice has chance built in: one in N, plus half points for a neighbour, plus a coin
        // flip for boost or cut. Three options sit at a third; the finer grids must stay near a quarter.
        var ceiling = level.Bands.Count <= 3 ? 0.36 : 0.30;
        Assert.True((double)points / max <= ceiling, $"{kind} level {number}: {(double)points / max:P0}");
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public void A_high_pass_left_in_the_middle_of_the_range_scores_little(int number)
    {
        var level = HighPassCatalog.Level(number);
        var middle = Math.Sqrt(level.LowHz * level.HighHz);
        var share = Share(seed =>
        {
            var session = HighPassSession.Create(level, 31.5, seed);
            while (!session.IsFinished)
            {
                session.Answer(HighPass.Of(level.Kind, middle));
                session.Next();
            }

            return session;
        });

        Assert.True(share <= Ceiling, $"high-pass level {number}: {share:P0}");
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    [InlineData(5)]
    public void A_correction_set_in_the_middle_of_the_range_scores_little(int number)
    {
        var level = CorrectionCatalog.Level(number);
        var share = Share(seed =>
        {
            var session = CorrectionSession.Create(level, 50, 10000, seed);
            while (!session.IsFinished)
            {
                // Keep what the level presets, park every band in the middle of the range.
                session.Answer([.. session.Current.Start.Select(b => b with { FrequencyHz = Math.Sqrt(50 * 10000) })]);
                session.Next();
            }

            return session;
        });

        Assert.True(share <= Ceiling, $"correction level {number}: {share:P0}");
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    public void Ring_out_cuts_spread_over_the_range_score_little(int number)
    {
        var level = RingOutCatalog.Level(number);
        // The best blind spread: the cuts split the range's octaves evenly.
        var octaves = Math.Log2(level.HighHz / level.LowHz);
        var cuts = Enumerable.Range(0, RingOutLevel.MaxMisses)
            .Select(i => level.LowHz * Math.Pow(2, octaves * (i + 0.5) / RingOutLevel.MaxMisses))
            .ToArray();
        var share = Share(seed =>
        {
            var session = RingOutSession.Create(level, 31.5, seed);
            while (!session.IsFinished)
            {
                var t = 2.0;
                foreach (var hz in cuts)
                {
                    if (session.IsCurrentAnswered)
                    {
                        break;
                    }

                    session.Cut(hz, t);
                    t += 1;
                }

                session.Next();
            }

            return session;
        });

        Assert.True(share <= Ceiling, $"ring out level {number}: {share:P0}");
    }

    private static double Share(Func<uint, ISessionProgress> play)
    {
        var (points, max) = (0, 0);
        for (uint seed = 1; seed <= Sessions; seed++)
        {
            var session = play(seed);
            (points, max) = (points + session.Points, max + session.MaxPoints);
        }

        return (double)points / max;
    }
}
