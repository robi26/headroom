namespace Headroom.Core.Frequencies;

/// <summary>A note in twelve-tone equal temperament, with the deviation in cents.</summary>
public sealed record NoteInfo(string Name, int Octave, double Cents)
{
    public override string ToString()
    {
        var cents = (int)Math.Round(Cents);
        var deviation = cents switch
        {
            0 => "",
            > 0 => $" +{cents} ct",
            _ => $" −{-cents} ct",
        };
        return $"{Name}{Octave}{deviation}";
    }
}

/// <summary>Note names for frequencies (A4 = 440 Hz).</summary>
public static class Notes
{
    public const double A4Hz = 440;

    private static readonly string[] Names = ["C", "C#", "D", "D#", "E", "F", "F#", "G", "G#", "A", "A#", "B"];

    public static NoteInfo Nearest(double frequencyHz)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(frequencyHz);
        var midi = 69 + 12 * Math.Log2(frequencyHz / A4Hz);
        var nearest = (int)Math.Round(midi);
        var cents = (midi - nearest) * 100;
        var name = Names[((nearest % 12) + 12) % 12];
        var octave = (int)Math.Floor(nearest / 12.0) - 1;
        return new NoteInfo(name, octave, cents);
    }

    /// <summary>Speed of sound in air at 20 °C.</summary>
    public const double SpeedOfSoundMetresPerSecond = 343;

    public static double WavelengthMetres(double frequencyHz)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(frequencyHz);
        return SpeedOfSoundMetresPerSecond / frequencyHz;
    }
}
