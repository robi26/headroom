namespace Headroom.Web;

/// <summary>
/// Marker for the app's texts in Resources/Strings.resx (English, the neutral language) and
/// Strings.de.resx (German). Components get them through <c>IStringLocalizer&lt;Strings&gt; L</c> (ADR-0014).
/// </summary>
#pragma warning disable CA1052 // A marker type for IStringLocalizer<T> must be instantiable as a type argument.
public sealed class Strings
#pragma warning restore CA1052
{
    private Strings()
    {
    }
}
