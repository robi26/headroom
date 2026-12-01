using Headroom.Core.Training;

namespace Headroom.Web.Training;

/// <summary>How a verdict looks: a mark, a word and a colour class (never colour alone).</summary>
public static class VerdictDisplay
{
    public static string Mark(Verdict verdict) => verdict switch
    {
        Verdict.Correct => "✓",
        Verdict.Close => "½",
        _ => "✗",
    };

    /// <summary>"correct", "close" or "wrong" in the current language.</summary>
    public static string Name(Microsoft.Extensions.Localization.IStringLocalizer l, Verdict verdict)
    {
        ArgumentNullException.ThrowIfNull(l);
        return l[$"Verdict.{verdict}"].Value;
    }

    /// <summary>"good", "near" or "bad", matching the feedback tokens.</summary>
    public static string CssClass(Verdict verdict) => verdict switch
    {
        Verdict.Correct => "good",
        Verdict.Close => "near",
        _ => "bad",
    };
}
