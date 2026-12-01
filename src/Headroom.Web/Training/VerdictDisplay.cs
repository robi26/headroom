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

    public static string Name(Verdict verdict) => verdict switch
    {
        Verdict.Correct => "correct",
        Verdict.Close => "close",
        _ => "wrong",
    };

    /// <summary>"good", "near" or "bad", matching the feedback tokens.</summary>
    public static string CssClass(Verdict verdict) => verdict switch
    {
        Verdict.Correct => "good",
        Verdict.Close => "near",
        _ => "bad",
    };
}
