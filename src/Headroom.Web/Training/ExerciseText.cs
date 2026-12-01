using System.Globalization;
using System.Net;
using Headroom.Core.Training;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.Localization;

namespace Headroom.Web.Training;

/// <summary>
/// User-facing text about exercises in the current language (ADR-0014). The catalogs in Headroom.Core
/// hold the data; names, descriptions and level summaries come from the resources.
/// </summary>
public static class ExerciseText
{
    public static string ExerciseName(this IStringLocalizer l, ExerciseKind kind) =>
        Get(l, $"Exercise.{ExerciseCatalog.Slug(kind)}.Name");

    public static string ExerciseDescription(this IStringLocalizer l, ExerciseKind kind) =>
        Get(l, $"Exercise.{ExerciseCatalog.Slug(kind)}.Description");

    /// <summary>"3 bands · +12 dB · pink noise", built from the level's data.</summary>
    public static string LevelSummary(this IStringLocalizer l, ExerciseLevel level)
    {
        ArgumentNullException.ThrowIfNull(level);
        var bands = Get(l, $"Level.BandCount.{level.Bands.Count}");
        if (level.Kind != ExerciseKind.EqBandId)
        {
            return Get(l, "Level.Frequency", bands);
        }

        var gain = $"{(level.WithCuts ? "±" : "+")}{level.GainDb.ToString(CultureInfo.InvariantCulture)} dB";
        return Get(l, "Level.EqBand", bands, gain);
    }

    /// <summary>Summary of a level of EQ correction, ring out or high-pass, which have fixed texts.</summary>
    public static string LevelSummary(this IStringLocalizer l, ExerciseKind kind, int number) =>
        Get(l, $"Level.{ExerciseCatalog.Slug(kind)}.{number}");

    /// <summary>"one octave", "two octaves", "4 octaves".</summary>
    public static string OctaveCount(this IStringLocalizer l, int n) => n is >= 1 and <= 3
        ? Get(l, $"Octaves.{n}")
        : Get(l, "Octaves.N", n);

    /// <summary>"1/6 oct" / "1/6 Okt.": an octave distance with the unit in the current language.</summary>
    public static string OctaveDistance(this IStringLocalizer l, double octaves) =>
        Get(l, "Eq.Oct", Headroom.Core.Formatting.AudioFormat.OctaveFractionNumber(octaves));

    /// <summary>"≈ 1 oct" as a bandwidth: the octave count with the unit in the current language.</summary>
    public static string OctaveWidth(this IStringLocalizer l, double octaves) =>
        Get(l, "Eq.Oct", Headroom.Core.Formatting.AudioFormat.OctavesNumber(octaves));

    /// <summary>
    /// A translated sentence with values set in mono, e.g. "You said {0}. It was {1}." Everything is
    /// HTML-encoded, so names from the user (track names) can't inject markup.
    /// </summary>
    public static MarkupString WithValues(this IStringLocalizer l, string key, params object[] values)
    {
        ArgumentNullException.ThrowIfNull(values);
        var template = WebUtility.HtmlEncode(Get(l, key));
        var spans = values.Select(v => (object)$"<span class=\"mono strong\">{WebUtility.HtmlEncode(Convert.ToString(v, CultureInfo.CurrentCulture))}</span>").ToArray();
        return new MarkupString(string.Format(CultureInfo.CurrentCulture, template, spans));
    }

    private static string Get(IStringLocalizer l, string key, params object[] args)
    {
        ArgumentNullException.ThrowIfNull(l);
        return args.Length == 0 ? l[key].Value : l[key, args].Value;
    }
}
