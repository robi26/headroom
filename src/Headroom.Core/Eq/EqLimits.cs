namespace Headroom.Core.Eq;

/// <summary>Ranges of the parametric EQ. The TypeScript engine has the same values in scales.ts.</summary>
public static class EqLimits
{
    public const int MinBands = 1;
    public const int MaxBands = 5;
    public const double MinFrequencyHz = 20;
    public const double MaxFrequencyHz = 20000;
    public const double MaxGainDb = 18;
    public const double MinQ = 0.3;
    public const double MaxQ = 12;

    /// <summary>Q of a one-octave bell, the default for new bands.</summary>
    public const double DefaultQ = 1.41;
}
