using System.Text.Json;
using Headroom.Core.Audio;
using Headroom.Core.Listening;
using Headroom.Core.Progress;
using Headroom.Core.Training;

namespace Headroom.Core.Tests;

public class ProgressStatsTests
{
    private static readonly JsonSerializerOptions Web = new(JsonSerializerDefaults.Web);
    private static readonly DateTimeOffset T0 = new(2026, 11, 1, 12, 0, 0, TimeSpan.Zero);

    private readonly List<SessionRecord> _sessions = [];
    private readonly List<IAnswerRecord> _answers = [];

    [Fact]
    public void Stored_answers_of_every_exercise_are_parsed_by_their_kind()
    {
        var session = Session(ExerciseKind.RingOut, 1, 0);
        IAnswerRecord[] records =
        [
            Band(Session(ExerciseKind.FrequencyRecognition, 1, 0), 1000, 1000),
            new CorrectionResultRecord(Guid.NewGuid(), session.Id, ExerciseKind.EqCorrection, 1, 0, [], [], 1, 4, 8, 10, T0, T0),
            Ring(session, 1000, pulled: true, 3, [1000]),
            HighPass(session, 0.2),
        ];
        var stored = records.Select(r => JsonSerializer.SerializeToElement(r, r.GetType(), Web)).ToList();

        var parsed = AnswerRecords.Parse(stored);

        Assert.Equal(records.Select(r => r.GetType()), parsed.Select(r => r.GetType()));
        Assert.Equal([1000.0], ((RingOutResultRecord)parsed[2]).Cuts!);
    }

    [Fact]
    public void Records_this_version_cannot_read_are_skipped()
    {
        var session = Session(ExerciseKind.FrequencyRecognition, 1, 0);
        var good = JsonSerializer.SerializeToElement(Band(session, 250, 250), Web);
        JsonElement[] stored =
        [
            JsonDocument.Parse("""{"kind":"compressor","id":"00000000-0000-0000-0000-000000000001"}""").RootElement,
            JsonDocument.Parse("""{"kind":"ring-out","cuts":"not a list"}""").RootElement,
            JsonDocument.Parse("""{"id":"no kind"}""").RootElement,
            JsonDocument.Parse("42").RootElement,
            good,
        ];

        Assert.IsType<ResultRecord>(Assert.Single(AnswerRecords.Parse(stored)));
    }

    [Fact]
    public void Nothing_stored_gives_an_empty_report()
    {
        var report = ProgressStats.Compute(new ProgressData([], []));

        Assert.True(report.IsEmpty);
        Assert.Empty(report.Exercises);
        Assert.Empty(report.WeakSpots);
        Assert.Null(report.RingOut);
    }

    [Fact]
    public void Totals_and_trends_count_sessions_with_answers_in_the_period()
    {
        Session(ExerciseKind.FrequencyRecognition, 1, 0, points: 8, max: 10);
        Session(ExerciseKind.FrequencyRecognition, 2, 1, points: 5, max: 10);
        Session(ExerciseKind.FrequencyRecognition, 3, 2, points: 0, max: 0, answered: 0); // started, never answered
        Session(ExerciseKind.HighPass, 1, 3, points: 30, max: 50);

        var all = ProgressStats.Compute(Data());
        var recent = ProgressStats.Compute(Data(), since: T0.AddDays(1));

        Assert.Equal((3, 43, 70), (all.Totals.Sessions, all.Totals.Points, all.Totals.MaxPoints));
        var frequency = all.Exercises[0];
        Assert.Equal(ExerciseKind.FrequencyRecognition, frequency.Kind);
        Assert.Equal(2, frequency.HighestLevel);
        Assert.Equal([0.8, 0.5], frequency.Trend.Select(p => p.Accuracy));
        Assert.Equal([ExerciseKind.FrequencyRecognition, ExerciseKind.HighPass], all.Exercises.Select(e => e.Kind));
        Assert.Equal(2, recent.Totals.Sessions);
        Assert.Equal([0.5], recent.Exercises[0].Trend.Select(p => p.Accuracy));
    }

    [Fact]
    public void Bands_count_exact_answers_and_what_they_were_taken_for()
    {
        var session = Session(ExerciseKind.FrequencyRecognition, 2, 0);
        Answers(session, 250, [250, 500, 500, 125, 250]);
        Answers(session, 1000, [1000, 2000]);

        var bands = ProgressStats.Compute(Data()).FrequencyBands;

        Assert.Equal([250.0, 1000.0], bands.Select(b => b.Band.CenterHz));
        Assert.Equal((5, 2, 0.4), (bands[0].Count, bands[0].Exact, bands[0].Share));
        Assert.Equal(500, bands[0].ConfusedWithHz);
        Assert.Null(bands[1].ConfusedWithHz); // one wrong answer is no pattern
    }

    [Fact]
    public void A_band_named_less_than_half_the_time_is_a_weak_spot_once_there_are_enough_answers()
    {
        var session = Session(ExerciseKind.FrequencyRecognition, 2, 0);
        Answers(session, 250, [500, 500, 250, 500]);      // 1 of 4: weak
        Answers(session, 8000, [4000, 16000, 8000, 4000, 8000]); // 2 of 5: weak, less so
        Answers(session, 63, [125, 125, 125]);             // 0 of 3: too few to tell
        Answers(session, 1000, [1000, 1000, 2000, 1000]);  // 3 of 4: fine

        var spots = ProgressStats.Compute(Data()).WeakSpots;

        Assert.Equal([250.0, 8000.0], spots.Select(s => s.FrequencyHz!.Value));
        Assert.All(spots, s => Assert.Equal((WeakSpotKind.Band, ExerciseKind.FrequencyRecognition), (s.What, s.Kind)));
        Assert.Equal(500, spots[0].ConfusedWithHz);
    }

    [Fact]
    public void Cuts_found_clearly_less_often_than_boosts_are_a_weak_spot()
    {
        var session = Session(ExerciseKind.EqBandId, 3, 0);
        foreach (var hz in new[] { 250.0, 500, 1000, 2000 })
        {
            _answers.Add(Band(session, hz, hz, gainDb: 12));
        }

        foreach (var (hz, answer) in new[] { (250.0, 500.0), (500, 1000), (1000, 1000), (2000, 4000) })
        {
            _answers.Add(Band(session, hz, answer, gainDb: -12));
        }

        var spot = Assert.Single(ProgressStats.Compute(Data()).WeakSpots);

        Assert.Equal((WeakSpotKind.Cuts, 0.25, 4), (spot.What, spot.Share, spot.Count));
    }

    [Fact]
    public void Ring_out_counts_regions_times_misses_and_where_first_cuts_land()
    {
        var session = Session(ExerciseKind.RingOut, 1, 0);
        // Low region: 1 of 4 pulled, first cuts an octave too high.
        _answers.Add(Ring(session, 200, pulled: false, null, [400, 400, 400]));
        _answers.Add(Ring(session, 300, pulled: false, null, [600, 600, 600]));
        _answers.Add(Ring(session, 250, pulled: false, null, [500, 500, 500]));
        _answers.Add(Ring(session, 400, pulled: true, 9, [800, 400]));
        // High region: all pulled at once.
        _answers.Add(Ring(session, 4000, pulled: true, 3, [4000]));
        _answers.Add(Ring(session, 3000, pulled: true, 5, [3000]));
        // Stored before cuts were recorded.
        _answers.Add(Ring(session, 1000, pulled: true, 4, null));

        var report = ProgressStats.Compute(Data());
        var ring = report.RingOut!;

        Assert.Equal((7, 4, 4.5), (ring.Count, ring.Pulled, ring.MedianSeconds!.Value));
        Assert.Equal(10.0 / 7, ring.AverageMisses, 6);
        Assert.Equal(4.0 / 6, ring.FirstCutBiasOctaves!.Value, 6); // four an octave high, two exact
        Assert.Equal(6, ring.FirstCuts);
        Assert.Equal([(125.0, 4, 1), (500, 1, 1), (2000, 2, 2)], ring.Regions.Select(r => (r.LowHz, r.Count, r.Pulled)));
        Assert.Equal(9, ring.Regions[0].MedianSeconds);
        Assert.Equal(
            [(WeakSpotKind.RingRegion, 125.0), (WeakSpotKind.RingBias, 0)],
            report.WeakSpots.Select(s => (s.What, s.LowHz ?? 0)).Order());
        Assert.True(report.WeakSpots.Single(s => s.What == WeakSpotKind.RingBias).BiasOctaves > 0);
    }

    [Fact]
    public void High_passes_set_consistently_too_high_are_a_weak_spot()
    {
        var session = Session(ExerciseKind.HighPass, 1, 0);
        foreach (var off in new[] { 0.5, 0.3, 0.1, -0.1 })
        {
            _answers.Add(HighPass(session, off));
        }

        var report = ProgressStats.Compute(Data());

        Assert.Equal(0.2, report.HighPass!.BiasOctaves, 6);
        Assert.Equal(0.25, report.HighPass.AverageOctavesOff, 6);
        var spot = Assert.Single(report.WeakSpots);
        Assert.Equal((WeakSpotKind.HighPassBias, 0.2), (spot.What, Math.Round(spot.BiasOctaves!.Value, 6)));
    }

    [Fact]
    public void Answers_of_sessions_before_the_period_do_not_count()
    {
        var old = Session(ExerciseKind.FrequencyRecognition, 2, 0);
        Answers(old, 250, [500, 500, 500, 500]);
        var recent = Session(ExerciseKind.FrequencyRecognition, 2, 10);
        Answers(recent, 250, [250, 250, 250, 500]);

        Assert.Single(ProgressStats.Compute(Data()).WeakSpots); // 3 of 8 over all time
        var report = ProgressStats.Compute(Data(), since: T0.AddDays(5));
        Assert.Empty(report.WeakSpots);
        Assert.Equal(4, report.FrequencyBands.Single().Count);
    }

    private ProgressData Data() => new(_sessions, _answers);

    private SessionRecord Session(ExerciseKind kind, int level, int day, int points = 5, int max = 10, int answered = 5)
    {
        var at = T0.AddDays(day);
        var session = new SessionRecord(Guid.NewGuid(), kind, level, 1, 5, PlaybackDevice.Headphones, at, at.AddMinutes(5), answered, points, max, at.AddMinutes(5));
        _sessions.Add(session);
        return session;
    }

    private void Answers(SessionRecord session, double hz, double[] answers)
    {
        foreach (var answer in answers)
        {
            _answers.Add(Band(session, hz, answer));
        }
    }

    private static ResultRecord Band(SessionRecord session, double hz, double answerHz, double gainDb = 0)
    {
        var off = (int)Math.Round(Math.Abs(Math.Log2(answerHz / hz)));
        return new ResultRecord(Guid.NewGuid(), session.Id, session.Kind, session.Level, 0, hz, gainDb, 1.41, answerHz,
            null, off, null, off == 0 ? 10 : 0, 10, session.CreatedAt, session.CreatedAt);
    }

    private static RingOutResultRecord Ring(SessionRecord session, double hz, bool pulled, double? seconds, double[]? cuts) =>
        new(Guid.NewGuid(), session.Id, ExerciseKind.RingOut, session.Level, 0, hz, new ProcessorSpec(FilterKind.Peaking, cuts?[^1] ?? hz, pulled ? -12 : 0, 2.87),
            pulled, seconds, 0, cuts, pulled ? 8 : 0, 10, session.CreatedAt, session.CreatedAt);

    private static HighPassResultRecord HighPass(SessionRecord session, double octavesOff) =>
        new(Guid.NewGuid(), session.Id, ExerciseKind.HighPass, session.Level, 0,
            new ProcessorSpec(FilterKind.HighPass, 100, 0, 0.71), new ProcessorSpec(FilterKind.HighPass, 100 * Math.Pow(2, octavesOff), 0, 0.71),
            octavesOff, 5, 10, session.CreatedAt, session.CreatedAt);
}
