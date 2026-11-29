using System.Text.Json;
using System.Text.RegularExpressions;
using Headroom.Core.Audio;
using Headroom.Core.Eq;

namespace Headroom.Core.Experiments;

/// <summary>Reads and checks the guided experiments, which are plain JSON data (ADR-0009).</summary>
public static partial class ExperimentCatalog
{
    private static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web);

    /// <summary>Parses the experiment list and validates it.</summary>
    /// <exception cref="InvalidDataException">The data is malformed or breaks a rule.</exception>
    public static IReadOnlyList<Experiment> Parse(string json)
    {
        List<Experiment>? experiments;
        try
        {
            experiments = JsonSerializer.Deserialize<List<Experiment>>(json, Options);
        }
        catch (JsonException ex)
        {
            throw new InvalidDataException($"Experiments are not valid JSON: {ex.Message}", ex);
        }

        if (experiments is null)
        {
            throw new InvalidDataException("Experiments must be a JSON array.");
        }

        var problems = Validate(experiments);
        if (problems.Count > 0)
        {
            throw new InvalidDataException("Invalid experiments:\n" + string.Join("\n", problems));
        }

        return experiments;
    }

    /// <summary>Returns a description of every rule an experiment breaks; empty when all are fine.</summary>
    public static IReadOnlyList<string> Validate(IReadOnlyList<Experiment> experiments)
    {
        ArgumentNullException.ThrowIfNull(experiments);
        var problems = new List<string>();
        var ids = new HashSet<string>(StringComparer.Ordinal);

        foreach (var e in experiments)
        {
            var where = $"'{e.Id}'";
            if (string.IsNullOrWhiteSpace(e.Id) || !IdPattern().IsMatch(e.Id))
            {
                problems.Add($"{where}: id must be lower-case words joined by hyphens.");
            }

            if (!ids.Add(e.Id))
            {
                problems.Add($"{where}: id is used twice.");
            }

            if (string.IsNullOrWhiteSpace(e.Title) || string.IsNullOrWhiteSpace(e.Summary))
            {
                problems.Add($"{where}: title and summary are required.");
            }

            if (e.Minutes is < 1 or > 30)
            {
                problems.Add($"{where}: minutes must be between 1 and 30.");
            }

            if (e.Steps is null || e.Steps.Count == 0)
            {
                problems.Add($"{where}: needs at least one step.");
                continue;
            }

            if (e.Tool == ExperimentTool.Tone && e.Source != SourceKind.Sine)
            {
                problems.Add($"{where}: tone experiments use the sine source.");
            }

            if (e.Tool == ExperimentTool.Eq && e.Steps[0].Bands is null)
            {
                problems.Add($"{where}: the first step of an EQ experiment must set the bands.");
            }

            if (e.Tool == ExperimentTool.Tone && e.Steps[0].FrequencyHz is null)
            {
                problems.Add($"{where}: the first step of a tone experiment must set the frequency.");
            }

            for (var i = 0; i < e.Steps.Count; i++)
            {
                problems.AddRange(ValidateStep(e, e.Steps[i], $"{where} step {i + 1}"));
            }
        }

        return problems;
    }

    private static IEnumerable<string> ValidateStep(Experiment experiment, ExperimentStep step, string where)
    {
        if (string.IsNullOrWhiteSpace(step.Text))
        {
            yield return $"{where}: text is required.";
        }

        if (experiment.Tool == ExperimentTool.Tone && (step.Bands is not null || step.Monitor is not null))
        {
            yield return $"{where}: tone steps cannot set bands or the monitor path.";
        }

        if (experiment.Tool == ExperimentTool.Eq && step.FrequencyHz is not null)
        {
            yield return $"{where}: EQ steps set bands, not a tone frequency.";
        }

        if (step.FrequencyHz is { } hz && hz is < EqLimits.MinFrequencyHz or > EqLimits.MaxFrequencyHz)
        {
            yield return $"{where}: frequency must be between 20 Hz and 20 kHz.";
        }

        if (step.Bands is { } bands)
        {
            if (bands.Count is < EqLimits.MinBands or > EqLimits.MaxBands)
            {
                yield return $"{where}: needs {EqLimits.MinBands} to {EqLimits.MaxBands} bands.";
            }

            foreach (var band in bands)
            {
                if (band != EqBands.Clamp(band))
                {
                    yield return $"{where}: a band is outside the EQ limits ({band}).";
                }
            }
        }
    }

    [GeneratedRegex("^[a-z0-9]+(-[a-z0-9]+)*$")]
    private static partial Regex IdPattern();
}
