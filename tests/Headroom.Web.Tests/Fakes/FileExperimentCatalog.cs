using Headroom.Core.Experiments;
using Headroom.Web.Experiments;

namespace Headroom.Web.Tests.Fakes;

/// <summary>The shipped experiments, read from the copied wwwroot/data/experiments.json.</summary>
public sealed class FileExperimentCatalog : IExperimentCatalog
{
    private static readonly Lazy<IReadOnlyList<Experiment>> All = new(() =>
        ExperimentCatalog.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Data", "experiments.json"))));

    public Task<IReadOnlyList<Experiment>> GetAllAsync() => Task.FromResult(All.Value);
}
