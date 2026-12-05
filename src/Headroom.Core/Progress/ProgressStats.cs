using System.Text.Json;
using Headroom.Core.Frequencies;
using Headroom.Core.Training;

namespace Headroom.Core.Progress;

/// <summary>Everything stored about training (ADR-0004), as read for statistics.</summary>
public sealed record ProgressData(IReadOnlyList<SessionRecord> Sessions, IReadOnlyList<IAnswerRecord> Answers);

/// <summary>Turns stored answers of every exercise back into their records.</summary>
public static class AnswerRecords
{
    private static readonly JsonSerializerOptions Web = new(JsonSerializerDefaults.Web);

    /// <summary>
    /// Parses stored answers by their <c>kind</c>. A record this version can't read (written by a newer
    /// version, or damaged) is skipped rather than hiding all the others.
    /// </summary>
    public static IReadOnlyList<IAnswerRecord> Parse(IEnumerable<JsonElement> stored)
    {
        ArgumentNullException.ThrowIfNull(stored);
        var answers = new List<IAnswerRecord>();
        foreach (var element in stored)
        {
            if (TryParse(element) is { } answer)
            {
                answers.Add(answer);
            }
        }

        return answers;
    }

    private static IAnswerRecord? TryParse(JsonElement element)
    {
        if (element.ValueKind != JsonValueKind.Object
            || !element.TryGetProperty("kind", out var kindElement)
            || kindElement.ValueKind != JsonValueKind.String
            || !ExerciseCatalog.TryParseSlug(kindElement.GetString(), out var kind))
        {
            return null;
        }

        try
        {
            return kind switch
            {
                ExerciseKind.EqCorrection => element.Deserialize<CorrectionResultRecord>(Web),
                ExerciseKind.RingOut => element.Deserialize<RingOutResultRecord>(Web),
                ExerciseKind.HighPass => element.Deserialize<HighPassResultRecord>(Web),
                _ => element.Deserialize<ResultRecord>(Web),
            };
        }
        catch (JsonException)
        {
            return null;
        }
    }
}

/// <summary>Totals over the chosen period.</summary>
public sealed record ProgressTotals(int Sessions, int Questions, int Points, int MaxPoints)
{
    public double Accuracy => MaxPoints == 0 ? 0 : (double)Points / MaxPoints;
}

/// <summary>One session in a trend line: when, at which level, and its share of the points.</summary>
public sealed record SessionPoint(DateTimeOffset At, int Level, double Accuracy);

/// <summary>How one exercise went over the period.</summary>
/// <param name="HighestLevel">The highest level with an answered question.</param>
/// <param name="Trend">Sessions with answers, oldest first (the last <see cref="ProgressStats.TrendLength"/>).</param>
public sealed record ExerciseProgress(
    ExerciseKind Kind,
    int Sessions,
    int Questions,
    int Points,
    int MaxPoints,
    int HighestLevel,
    DateTimeOffset LastAt,
    IReadOnlyList<SessionPoint> Trend)
{
    public double Accuracy => MaxPoints == 0 ? 0 : (double)Points / MaxPoints;
}

/// <summary>Answers to questions in one octave band: how often the band was named exactly.</summary>
/// <param name="ConfusedWithHz">The band most often answered instead, when it happened at least twice.</param>
/// <param name="Cuts">Questions where the band was cut (EQ boost/cut ID); the rest were boosts or tones.</param>
public sealed record BandAccuracy(OctaveBand Band, int Count, int Exact, double? ConfusedWithHz, int Cuts, int CutsExact)
{
    public double Share => Count == 0 ? 0 : (double)Exact / Count;

    public int Boosts => Count - Cuts;

    public int BoostsExact => Exact - CutsExact;
}

/// <summary>Rings in one frequency region.</summary>
public sealed record RingRegion(double LowHz, double HighHz, int Count, int Pulled, double? MedianSeconds)
{
    public double Share => Count == 0 ? 0 : (double)Pulled / Count;
}

/// <summary>How ringing out went.</summary>
/// <param name="FirstCutBiasOctaves">Mean of first cut minus ring, in octaves (positive: too high); null without cuts.</param>
public sealed record RingOutProgress(int Count, int Pulled, double? MedianSeconds, double AverageMisses, double? FirstCutBiasOctaves, int FirstCuts, IReadOnlyList<RingRegion> Regions)
{
    public double Share => Count == 0 ? 0 : (double)Pulled / Count;
}

/// <summary>How high-pass matching went.</summary>
/// <param name="AverageOctavesOff">Mean distance to the hidden corner, in octaves.</param>
/// <param name="BiasOctaves">Mean of user's corner minus hidden corner (positive: set too high).</param>
public sealed record HighPassProgress(int Count, double AverageOctavesOff, double BiasOctaves);

/// <summary>What a weak spot is about.</summary>
public enum WeakSpotKind
{
    /// <summary>A band named exactly less than half the time.</summary>
    Band,

    /// <summary>Cuts are found clearly less often than boosts.</summary>
    Cuts,

    /// <summary>A frequency region where rings are often not pulled.</summary>
    RingRegion,

    /// <summary>First cuts land consistently too high or too low.</summary>
    RingBias,

    /// <summary>High-passes set consistently too high or too low.</summary>
    HighPassBias,
}

/// <summary>Something to practise, with what the page needs to explain it and link to Explore.</summary>
/// <param name="FrequencyHz">The band, or the middle of the ring region; null for cuts and biases.</param>
/// <param name="Share">Share right (bands, cuts, regions); 0 for biases.</param>
/// <param name="BiasOctaves">The bias for RingBias and HighPassBias.</param>
public sealed record WeakSpot(
    WeakSpotKind What,
    ExerciseKind Kind,
    double? FrequencyHz,
    double Share,
    int Count,
    double? ConfusedWithHz = null,
    double? BiasOctaves = null,
    double? LowHz = null,
    double? HighHz = null);

/// <summary>The statistics of the Progress page (ADR-0007, ADR-0009).</summary>
public sealed record ProgressReport(
    ProgressTotals Totals,
    IReadOnlyList<ExerciseProgress> Exercises,
    IReadOnlyList<BandAccuracy> FrequencyBands,
    IReadOnlyList<BandAccuracy> EqBands,
    RingOutProgress? RingOut,
    HighPassProgress? HighPass,
    IReadOnlyList<WeakSpot> WeakSpots)
{
    public bool IsEmpty => Totals.Questions == 0;
}

/// <summary>Computes <see cref="ProgressReport"/>s. Thresholds are tuning (ADR-0007), kept here.</summary>
public static class ProgressStats
{
    /// <summary>Fewer answers than this say nothing about a band, region or bias.</summary>
    public const int MinAnswers = 4;

    /// <summary>A band named exactly less often than this is a weak spot.</summary>
    public const double WeakShare = 0.5;

    /// <summary>Rings pulled less often than this in a region make it a weak spot.</summary>
    public const double WeakRingShare = 0.6;

    /// <summary>A mean first cut this far off is a habit, not chance.</summary>
    public const double RingBiasOctaves = 0.25;

    /// <summary>A mean high-pass offset this far off is a habit (full points end at 1/6 octave).</summary>
    public const double HighPassBiasOctaves = 1.0 / 6;

    /// <summary>Cuts are a weak spot when their share is this much below that of boosts.</summary>
    public const double CutsGap = 0.15;

    /// <summary>Sessions shown in a trend line.</summary>
    public const int TrendLength = 20;

    /// <summary>Weak spots listed, most urgent first.</summary>
    public const int MaxWeakSpots = 4;

    /// <summary>Where rings are counted: the ring-out range in three regions.</summary>
    public static IReadOnlyList<(double LowHz, double HighHz)> RingRegions { get; } = [(125, 500), (500, 2000), (2000, 8000)];

    /// <param name="since">Only sessions and answers from then on; null for everything.</param>
    public static ProgressReport Compute(ProgressData data, DateTimeOffset? since = null)
    {
        ArgumentNullException.ThrowIfNull(data);
        var sessions = data.Sessions.Where(s => s.Answered > 0 && (since is null || s.CreatedAt >= since)).ToList();
        var sessionIds = sessions.Select(s => s.Id).ToHashSet();
        var answers = data.Answers.Where(a => sessionIds.Contains(a.SessionId)).ToList();

        var totals = new ProgressTotals(sessions.Count, sessions.Sum(s => s.Answered), sessions.Sum(s => s.Points), sessions.Sum(s => s.MaxPoints));
        var exercises = ExerciseCatalog.AllKinds
            .Select(kind => Exercise(kind, [.. sessions.Where(s => s.Kind == kind)]))
            .OfType<ExerciseProgress>()
            .ToList();

        var bandResults = answers.OfType<ResultRecord>().ToList();
        var frequencyBands = Bands([.. bandResults.Where(r => r.Kind == ExerciseKind.FrequencyRecognition)]);
        var eqBands = Bands([.. bandResults.Where(r => r.Kind == ExerciseKind.EqBandId)]);
        var ringOut = RingOut([.. answers.OfType<RingOutResultRecord>()]);
        var highPass = HighPass([.. answers.OfType<HighPassResultRecord>()]);

        var weakSpots = WeakSpots(frequencyBands, eqBands, ringOut, highPass);
        return new ProgressReport(totals, exercises, frequencyBands, eqBands, ringOut, highPass, weakSpots);
    }

    private static ExerciseProgress? Exercise(ExerciseKind kind, List<SessionRecord> sessions)
    {
        if (sessions.Count == 0)
        {
            return null;
        }

        var ordered = sessions.OrderBy(s => s.CreatedAt).ToList();
        var trend = ordered.TakeLast(TrendLength).Select(s => new SessionPoint(s.CreatedAt, s.Level, s.Accuracy)).ToList();
        return new ExerciseProgress(
            kind,
            sessions.Count,
            sessions.Sum(s => s.Answered),
            sessions.Sum(s => s.Points),
            sessions.Sum(s => s.MaxPoints),
            sessions.Max(s => s.Level),
            ordered[^1].UpdatedAt,
            trend);
    }

    /// <summary>Per ISO octave band, for the bands that were asked.</summary>
    private static List<BandAccuracy> Bands(List<ResultRecord> results)
    {
        var bands = OctaveBands.Iso;
        var list = new List<BandAccuracy>();
        foreach (var group in results.GroupBy(r => OctaveBands.NearestIndex(r.FrequencyHz, bands)).OrderBy(g => g.Key))
        {
            var answers = group.ToList();
            var exact = answers.Count(r => r.BandStepsOff == 0);
            var cuts = answers.Where(r => r.GainDb < 0).ToList();
            var confused = answers
                .Where(r => r.BandStepsOff != 0)
                .GroupBy(r => bands[OctaveBands.NearestIndex(r.AnswerHz, bands)].CenterHz)
                .Select(g => (Hz: g.Key, Count: g.Count()))
                .OrderByDescending(g => g.Count)
                .ThenBy(g => g.Hz)
                .FirstOrDefault();
            list.Add(new BandAccuracy(
                bands[group.Key],
                answers.Count,
                exact,
                confused.Count >= 2 ? confused.Hz : null,
                cuts.Count,
                cuts.Count(r => r.BandStepsOff == 0)));
        }

        return list;
    }

    private static RingOutProgress? RingOut(List<RingOutResultRecord> rings)
    {
        if (rings.Count == 0)
        {
            return null;
        }

        var firstCuts = rings
            .Where(r => r.Cuts is { Count: > 0 })
            .Select(r => Math.Log2(r.Cuts![0] / r.RingHz))
            .ToList();
        var regions = RingRegions
            .Select(region =>
            {
                var inRegion = rings.Where(r => r.RingHz >= region.LowHz && (r.RingHz < region.HighHz || region.HighHz == RingRegions[^1].HighHz && r.RingHz <= region.HighHz)).ToList();
                return new RingRegion(region.LowHz, region.HighHz, inRegion.Count, inRegion.Count(r => r.Pulled), Median(inRegion));
            })
            .Where(r => r.Count > 0)
            .ToList();
        return new RingOutProgress(
            rings.Count,
            rings.Count(r => r.Pulled),
            Median(rings),
            rings.Average(Misses),
            firstCuts.Count == 0 ? null : firstCuts.Average(),
            firstCuts.Count,
            regions);
    }

    /// <summary>Cuts that missed: all of them for a missed ring, all but the last for a pulled one.</summary>
    private static int Misses(RingOutResultRecord ring) =>
        ring.Cuts is not { } cuts ? 0 : ring.Pulled ? Math.Max(0, cuts.Count - 1) : cuts.Count;

    private static double? Median(List<RingOutResultRecord> rings)
    {
        var seconds = rings.Where(r => r.Pulled && r.Seconds is not null).Select(r => r.Seconds!.Value).Order().ToList();
        if (seconds.Count == 0)
        {
            return null;
        }

        var middle = seconds.Count / 2;
        return seconds.Count % 2 == 1 ? seconds[middle] : (seconds[middle - 1] + seconds[middle]) / 2;
    }

    private static HighPassProgress? HighPass(List<HighPassResultRecord> answers) =>
        answers.Count == 0
            ? null
            : new HighPassProgress(answers.Count, answers.Average(a => Math.Abs(a.OctavesOff)), answers.Average(a => a.OctavesOff));

    private static List<WeakSpot> WeakSpots(List<BandAccuracy> frequencyBands, List<BandAccuracy> eqBands, RingOutProgress? ringOut, HighPassProgress? highPass)
    {
        // Each candidate carries how urgent it is: how far below the bar it is.
        var spots = new List<(double Urgency, WeakSpot Spot)>();

        void AddBands(ExerciseKind kind, List<BandAccuracy> bands)
        {
            foreach (var band in bands.Where(b => b.Count >= MinAnswers && b.Share < WeakShare))
            {
                spots.Add((WeakShare - band.Share, new WeakSpot(WeakSpotKind.Band, kind, band.Band.CenterHz, band.Share, band.Count, band.ConfusedWithHz)));
            }
        }

        AddBands(ExerciseKind.FrequencyRecognition, frequencyBands);
        AddBands(ExerciseKind.EqBandId, eqBands);

        var cuts = eqBands.Sum(b => b.Cuts);
        var boosts = eqBands.Sum(b => b.Boosts);
        if (cuts >= MinAnswers && boosts >= MinAnswers)
        {
            var cutShare = (double)eqBands.Sum(b => b.CutsExact) / cuts;
            var boostShare = (double)eqBands.Sum(b => b.BoostsExact) / boosts;
            if (cutShare < WeakShare && boostShare - cutShare >= CutsGap)
            {
                spots.Add((boostShare - cutShare, new WeakSpot(WeakSpotKind.Cuts, ExerciseKind.EqBandId, null, cutShare, cuts)));
            }
        }

        if (ringOut is not null)
        {
            foreach (var region in ringOut.Regions.Where(r => r.Count >= MinAnswers && r.Share < WeakRingShare))
            {
                spots.Add((WeakRingShare - region.Share, new WeakSpot(
                    WeakSpotKind.RingRegion, ExerciseKind.RingOut, Math.Sqrt(region.LowHz * region.HighHz), region.Share, region.Count,
                    LowHz: region.LowHz, HighHz: region.HighHz)));
            }

            if (ringOut.FirstCutBiasOctaves is { } bias && ringOut.FirstCuts >= MinAnswers && Math.Abs(bias) >= RingBiasOctaves)
            {
                spots.Add((Math.Abs(bias) - RingBiasOctaves, new WeakSpot(WeakSpotKind.RingBias, ExerciseKind.RingOut, null, 0, ringOut.FirstCuts, BiasOctaves: bias)));
            }
        }

        if (highPass is not null && highPass.Count >= MinAnswers && Math.Abs(highPass.BiasOctaves) >= HighPassBiasOctaves)
        {
            spots.Add((Math.Abs(highPass.BiasOctaves) - HighPassBiasOctaves, new WeakSpot(WeakSpotKind.HighPassBias, ExerciseKind.HighPass, null, 0, highPass.Count, BiasOctaves: highPass.BiasOctaves)));
        }

        return [.. spots.OrderByDescending(s => s.Urgency).Take(MaxWeakSpots).Select(s => s.Spot)];
    }
}
