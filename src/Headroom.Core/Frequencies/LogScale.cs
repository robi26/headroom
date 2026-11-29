namespace Headroom.Core.Frequencies;

/// <summary>Maps values on a logarithmic range to positions 0..1, e.g. for frequency or Q sliders.</summary>
public readonly record struct LogScale(double Min, double Max)
{
    public static LogScale AudibleFrequencies { get; } = new(20, 20000);

    public double ToUnit(double value)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(value);
        return Math.Clamp((Math.Log(value) - Math.Log(Min)) / (Math.Log(Max) - Math.Log(Min)), 0, 1);
    }

    public double FromUnit(double unit) =>
        Math.Exp(Math.Log(Min) + Math.Clamp(unit, 0, 1) * (Math.Log(Max) - Math.Log(Min)));
}
