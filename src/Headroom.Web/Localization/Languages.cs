using System.Globalization;

namespace Headroom.Web.Localization;

/// <summary>A language the app is translated into (ADR-0014).</summary>
/// <param name="Code">Two-letter code, also the stored setting and the resource culture ("en", "de").</param>
/// <param name="NativeName">How the language calls itself, for the switcher.</param>
/// <param name="CultureName">Culture for dates and texts. German uses de-CH: Swiss orthography (ss) and a decimal point, as on consoles.</param>
public sealed record Language(string Code, string NativeName, string CultureName)
{
    public CultureInfo Culture => CultureInfo.GetCultureInfo(CultureName);
}

public static class Languages
{
    public const string StorageKey = "language";

    public static Language English { get; } = new("en", "English", "en");

    public static Language German { get; } = new("de", "Deutsch", "de-CH");

    public static IReadOnlyList<Language> Supported { get; } = [English, German];

    /// <summary>The language in use, from the current UI culture.</summary>
    public static Language Current =>
        Supported.FirstOrDefault(l => l.Code == CultureInfo.CurrentUICulture.TwoLetterISOLanguageName) ?? English;

    /// <summary>
    /// The stored choice if it is supported; otherwise the first supported browser language
    /// ("de-AT" counts as German); otherwise English.
    /// </summary>
    public static Language Pick(string? stored, IEnumerable<string> browserLanguages)
    {
        ArgumentNullException.ThrowIfNull(browserLanguages);
        if (Find(stored) is { } chosen)
        {
            return chosen;
        }

        foreach (var tag in browserLanguages)
        {
            if (Find(tag.Split('-', '_')[0]) is { } match)
            {
                return match;
            }
        }

        return English;
    }

    /// <summary>
    /// Like <see cref="Pick(string?, IEnumerable{string})"/>, but a supported language requested in the
    /// address (?lang=de, used when the browser refuses to store the choice) wins over everything.
    /// </summary>
    public static Language Pick(string? requested, string? stored, IEnumerable<string> browserLanguages) =>
        Find(requested) ?? Pick(stored, browserLanguages);

    /// <summary>Query parameter that carries the language through a reload when it can't be stored.</summary>
    public const string QueryParameter = "lang";

    public static Language? Find(string? code) =>
        Supported.FirstOrDefault(l => string.Equals(l.Code, code, StringComparison.OrdinalIgnoreCase));
}
