using Headroom.Core.Training;
using Headroom.Web.Training;
using Microsoft.Extensions.DependencyInjection;

namespace Headroom.Web.Tests;

public class TrainingServiceTests : WebTestContext
{
    private TrainingService Training => Services.GetRequiredService<TrainingService>();

    [Fact]
    public async Task An_answer_still_being_saved_updates_its_own_session_even_if_another_starts()
    {
        GivenListeningSetup();
        var first = await Training.StartAsync(ExerciseCatalog.Level(ExerciseKind.EqBandId, 1), seed: 1);
        var firstId = Training.ActiveRecord!.Id;
        Progress.SaveGate = new TaskCompletionSource();

        var (score, saved) = Training.Answer(new Answer(first.Current.BandIndex));
        Training.End();
        Progress.SaveGate.SetResult();
        await saved;
        var second = await Training.StartAsync(ExerciseCatalog.Level(ExerciseKind.FrequencyRecognition, 1), seed: 2);

        var stored = Progress.Sessions.Single(s => s.Id == firstId);
        Assert.Equal((1, score.Points), (stored.Answered, stored.Points));
        Assert.Equal(firstId, Assert.Single(Progress.Results).SessionId);
        Assert.Equal(2, Progress.Sessions.Count);
        Assert.Same(second, Training.Active);
    }
}
