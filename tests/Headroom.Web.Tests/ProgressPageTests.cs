using Bunit;
using Headroom.Core.Audio;
using Headroom.Core.Listening;
using Headroom.Core.Training;
using ProgressPage = Headroom.Web.Pages.Progress;

namespace Headroom.Web.Tests;

public class ProgressPageTests : WebTestContext
{
    private static readonly DateTimeOffset Now = DateTimeOffset.UtcNow;

    [Fact]
    public void Without_training_it_says_so_and_points_to_Train()
    {
        var cut = Render<ProgressPage>();

        cut.WaitForAssertion(() => Assert.Contains("Nothing to show yet", cut.Find("#stats-empty").TextContent, StringComparison.Ordinal));
        Assert.Equal("train", cut.Find("#stats-empty a").GetAttribute("href"));
        Assert.Empty(cut.FindAll(".seg"));
    }

    [Fact]
    public async Task Shows_totals_bands_and_a_weak_band_with_a_way_to_practise_it()
    {
        var session = await SessionAsync(ExerciseKind.FrequencyRecognition, level: 2, Now.AddDays(-1), points: 9, max: 20);
        await AnswersAsync(session, 250, [500, 500, 250, 500]);
        await AnswersAsync(session, 1000, [1000, 1000, 1000, 2000]);

        var cut = Render<ProgressPage>();

        cut.WaitForAssertion(() => Assert.NotNull(cut.Find("#stats-totals")));
        Assert.Contains("45 %", cut.Find("#stats-totals").TextContent, StringComparison.Ordinal);
        var spot = cut.Find("#weak-spots .spot");
        Assert.Contains("250 Hz · 25 % named exactly", spot.TextContent, StringComparison.Ordinal);
        Assert.Contains("Most often taken for 500 Hz.", spot.TextContent, StringComparison.Ordinal);
        Assert.Equal(["explore/tone?hz=250", "train/frequency"], spot.QuerySelectorAll("a").Select(a => a.GetAttribute("href")));
        var bands = cut.FindAll("#stats-card-frequency .band");
        Assert.Equal(2, bands.Count);
        Assert.Equal("250: 1 of 4 answers exact · weak spot", bands[0].GetAttribute("aria-label"));
        Assert.Contains("up to level 2", cut.Find("#stats-card-frequency").TextContent, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Ring_out_weak_spots_link_to_the_guided_experiment_by_its_title()
    {
        var session = await SessionAsync(ExerciseKind.RingOut, level: 1, Now.AddDays(-2), points: 8, max: 40);
        foreach (var hz in new[] { 200.0, 250, 300, 400 })
        {
            await Progress.AddResultAsync(new RingOutResultRecord(Guid.NewGuid(), session.Id, ExerciseKind.RingOut, 1, 0, hz,
                new ProcessorSpec(FilterKind.Peaking, hz, 0, 2.87), false, null, 0, [hz * 3, hz * 3, hz * 3], 0, 10, session.CreatedAt, session.CreatedAt));
        }

        var cut = Render<ProgressPage>();

        cut.WaitForAssertion(() => Assert.NotEmpty(cut.FindAll("#weak-spots .spot")));
        var region = cut.FindAll("#weak-spots .spot").Single(s => s.TextContent.Contains("Feedback 125 Hz–500 Hz", StringComparison.Ordinal));
        var explore = region.QuerySelector("a")!;
        Assert.Equal("explore/eq?experiment=sweep-a-narrow-boost", explore.GetAttribute("href"));
        Assert.Contains("Try: Sweep a narrow boost", explore.TextContent, StringComparison.Ordinal);
        Assert.Contains("Your first cut is", cut.Find("#weak-spots").TextContent, StringComparison.Ordinal);
        Assert.Contains("0 %", cut.Find("#stats-card-ring-out .regions").TextContent, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Older_training_is_shown_rather_than_an_empty_month_and_the_period_can_be_changed()
    {
        var session = await SessionAsync(ExerciseKind.HighPass, level: 1, Now.AddDays(-90), points: 30, max: 50);
        await Progress.AddResultAsync(new HighPassResultRecord(Guid.NewGuid(), session.Id, ExerciseKind.HighPass, 1, 0,
            new ProcessorSpec(FilterKind.HighPass, 100, 0, 0.71), new ProcessorSpec(FilterKind.HighPass, 120, 0, 0.71), 0.26, 6, 10, session.CreatedAt, session.CreatedAt));

        var cut = Render<ProgressPage>();

        cut.WaitForAssertion(() => Assert.NotNull(cut.Find("#stats-card-high-pass")));
        Assert.Equal("true", cut.FindAll("button").Single(b => b.TextContent.Trim() == "All").GetAttribute("aria-pressed"));

        cut.FindAll("button").Single(b => b.TextContent.Trim() == "7 days").Click();

        Assert.Contains("No training in this period", cut.Find("#stats-empty").TextContent, StringComparison.Ordinal);
    }

    [Fact]
    public void A_browser_that_refuses_storage_gets_the_reason()
    {
        Progress.Unavailable = true;

        var cut = Render<ProgressPage>();

        cut.WaitForAssertion(() => Assert.Contains("could not be read", cut.Find("[role=alert]").TextContent, StringComparison.Ordinal));
    }

    private async Task<SessionRecord> SessionAsync(ExerciseKind kind, int level, DateTimeOffset at, int points, int max)
    {
        var session = new SessionRecord(Guid.NewGuid(), kind, level, 1, 5, PlaybackDevice.Headphones, at, at.AddMinutes(5), 5, points, max, at.AddMinutes(5));
        await Progress.SaveSessionAsync(session);
        return session;
    }

    private async Task AnswersAsync(SessionRecord session, double hz, double[] answers)
    {
        foreach (var answer in answers)
        {
            var off = (int)Math.Round(Math.Abs(Math.Log2(answer / hz)));
            await Progress.AddResultAsync(new ResultRecord(Guid.NewGuid(), session.Id, session.Kind, session.Level, 0, hz, 0, 0, answer,
                null, off, null, off == 0 ? 10 : 0, 10, session.CreatedAt, session.CreatedAt));
        }
    }
}
