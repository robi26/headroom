using Headroom.Core.Experiments;

namespace Headroom.Web.Experiments;

/// <summary>The guided experiments shipped with the app (ADR-0009).</summary>
public interface IExperimentCatalog
{
    Task<IReadOnlyList<Experiment>> GetAllAsync();

    async Task<Experiment?> FindAsync(string? id) =>
        string.IsNullOrEmpty(id) ? null : (await GetAllAsync()).FirstOrDefault(e => e.Id == id);
}

/// <summary>
/// Loads the experiments once: wwwroot/data/experiments.{language}.json for a translated language
/// (ADR-0014), wwwroot/data/experiments.json for English or when there is no translation.
/// </summary>
public sealed class HttpExperimentCatalog(HttpClient http) : IExperimentCatalog
{
    private Task<IReadOnlyList<Experiment>>? _all;

    /// <summary>Loads once; a failed load (e.g. offline) is tried again on the next call.</summary>
    public Task<IReadOnlyList<Experiment>> GetAllAsync()
    {
        if (_all is null || _all.IsFaulted || _all.IsCanceled)
        {
            _all = LoadAsync();
        }

        return _all;
    }

    private async Task<IReadOnlyList<Experiment>> LoadAsync()
    {
        var language = Localization.Languages.Current;
        if (language != Localization.Languages.English)
        {
            using var response = await http.GetAsync(new Uri($"data/experiments.{language.Code}.json", UriKind.Relative));
            if (response.IsSuccessStatusCode)
            {
                return ExperimentCatalog.Parse(await response.Content.ReadAsStringAsync());
            }
        }

        var json = await http.GetStringAsync(new Uri("data/experiments.json", UriKind.Relative));
        return ExperimentCatalog.Parse(json);
    }
}
