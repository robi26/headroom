using Headroom.Core.Audio;
using Headroom.Core.Experiments;

namespace Headroom.Core.Tests;

public class ExperimentCatalogTests
{
    [Fact]
    public void Shipped_experiments_are_valid()
    {
        var json = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Data", "experiments.json"));

        var experiments = ExperimentCatalog.Parse(json);

        Assert.InRange(experiments.Count, 3, 10);
        Assert.Contains(experiments, e => e.Tool == ExperimentTool.Eq);
        Assert.Contains(experiments, e => e.Tool == ExperimentTool.Tone);
    }

    [Fact]
    public void Parses_presets()
    {
        var experiments = ExperimentCatalog.Parse("""
            [{
              "id": "q-demo", "title": "Q", "tool": "eq", "minutes": 2, "summary": "S", "source": "pink",
              "steps": [
                { "text": "One", "bands": [{ "kind": "peaking", "frequencyHz": 1000, "gainDb": 6, "q": 4.32 }], "monitor": "b" },
                { "text": "Two" }
              ]
            }]
            """);

        var step = experiments[0].Steps[0];
        Assert.Equal(MonitorPath.B, step.Monitor);
        Assert.Equal(new ProcessorSpec(FilterKind.Peaking, 1000, 6, 4.32), Assert.Single(step.Bands!));
        Assert.Null(experiments[0].Steps[1].Bands);
    }

    [Theory]
    [InlineData("""[{"id":"Bad Id","title":"T","tool":"eq","minutes":2,"summary":"S","source":"pink","steps":[{"text":"x","bands":[{"kind":"peaking","frequencyHz":1000,"gainDb":0,"q":1}]}]}]""", "id must be")]
    [InlineData("""[{"id":"a","title":"T","tool":"eq","minutes":2,"summary":"S","source":"pink","steps":[{"text":"x"}]}]""", "must set the bands")]
    [InlineData("""[{"id":"a","title":"T","tool":"eq","minutes":2,"summary":"S","source":"pink","steps":[{"text":"x","bands":[{"kind":"peaking","frequencyHz":1000,"gainDb":30,"q":1}]}]}]""", "outside the EQ limits")]
    [InlineData("""[{"id":"a","title":"T","tool":"tone","minutes":2,"summary":"S","source":"sine","steps":[{"text":"x","frequencyHz":30000}]}]""", "between 20 Hz and 20 kHz")]
    [InlineData("""[{"id":"a","title":"T","tool":"tone","minutes":2,"summary":"S","source":"pink","steps":[{"text":"x","frequencyHz":440}]}]""", "use the sine source")]
    [InlineData("""[{"id":"a","title":"T","tool":"eq","minutes":2,"summary":"S","source":"pink","steps":[]}]""", "at least one step")]
    [InlineData("not json", "not valid JSON")]
    public void Rejects_invalid_experiments(string json, string expectedProblem)
    {
        var error = Assert.Throws<InvalidDataException>(() => ExperimentCatalog.Parse(json));
        Assert.Contains(expectedProblem, error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Rejects_duplicate_ids()
    {
        const string one = """{"id":"a","title":"T","tool":"tone","minutes":2,"summary":"S","source":"sine","steps":[{"text":"x","frequencyHz":440}]}""";
        var error = Assert.Throws<InvalidDataException>(() => ExperimentCatalog.Parse($"[{one},{one}]"));
        Assert.Contains("used twice", error.Message, StringComparison.Ordinal);
    }
}
