using System.Globalization;

namespace Headroom.Core.Formatting;

/// <summary>How values are shown to users. Matches the TypeScript widgets (scales.ts).</summary>
public static class AudioFormat
{
    private const char Minus = '−';
    private static readonly CultureInfo Invariant = CultureInfo.InvariantCulture;

    /// <summary>"31.5 Hz", "250 Hz", "1.2 kHz", "12.5 kHz".</summary>
    public static string Hz(double hz)
    {
        if (hz < 1000)
        {
            return hz < 100
                ? $"{Trim(hz.ToString("0.0", Invariant))} Hz"
                : $"{Math.Round(hz).ToString(Invariant)} Hz";
        }

        var khz = hz / 1000;
        return $"{Trim(khz.ToString(hz >= 10000 ? "0.0" : "0.00", Invariant))} kHz";
    }

    /// <summary>"+6.0 dB", "−3.5 dB", "0.0 dB" (real minus sign).</summary>
    public static string Db(double db)
    {
        // Half away from zero, like JavaScript toFixed on the absolute value (scales.ts).
        var rounded = Math.Round(db, 1, MidpointRounding.AwayFromZero);
        var sign = rounded > 0 ? "+" : rounded < 0 ? Minus.ToString() : "";
        return $"{sign}{Math.Abs(rounded).ToString("0.0", Invariant)} dB";
    }

    public static string Q(double q) => q.ToString("0.00", Invariant);

    /// <summary>"1 oct", "0.33 oct", "2.0 oct".</summary>
    public static string Octaves(double octaves) => $"{OctavesNumber(octaves)} oct";

    /// <summary>The number of <see cref="Octaves"/> without the unit, for texts that place it themselves.</summary>
    public static string OctavesNumber(double octaves) =>
        Trim(octaves.ToString(octaves >= 1 ? "0.0" : "0.00", Invariant));

    /// <summary>
    /// An octave distance as musicians and engineers say it: "1/12 oct", "1/6 oct", "1/3 oct",
    /// "1/2 oct", "5/6 oct" (rounded to twelfths, reduced), "1.3 oct" from about an octave.
    /// </summary>
    public static string OctaveFraction(double octaves) => $"{OctaveFractionNumber(octaves)} oct";

    /// <summary>The number of <see cref="OctaveFraction"/> without the unit: "1/6", "1.3", "0".</summary>
    public static string OctaveFractionNumber(double octaves)
    {
        var off = Math.Abs(octaves);
        if (off >= 0.96)
        {
            return off.ToString("0.0", Invariant);
        }

        var twelfths = (int)Math.Round(off * 12);
        if (twelfths == 0)
        {
            return "0";
        }

        var divisor = Gcd(twelfths, 12);
        return $"{twelfths / divisor}/{12 / divisor}";
    }

    private static int Gcd(int a, int b) => b == 0 ? a : Gcd(b, a % b);

    /// <summary>"1.37 m", "34 cm", "2.1 cm".</summary>
    public static string Length(double metres) => metres switch
    {
        >= 1 => $"{metres.ToString("0.00", Invariant)} m",
        >= 0.1 => $"{Math.Round(metres * 100).ToString(Invariant)} cm",
        _ => $"{(metres * 100).ToString("0.0", Invariant)} cm",
    };

    private static string Trim(string number) =>
        number.Contains('.', StringComparison.Ordinal) ? number.TrimEnd('0').TrimEnd('.') : number;
}
