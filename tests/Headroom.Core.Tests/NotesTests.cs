using Headroom.Core.Frequencies;

namespace Headroom.Core.Tests;

public class NotesTests
{
    [Theory]
    [InlineData(440, "A4")]
    [InlineData(261.63, "C4")]
    [InlineData(55, "A1")]
    [InlineData(1000, "B5 +21 ct")]
    [InlineData(430, "A4 −40 ct")]
    [InlineData(450, "A4 +39 ct")]
    public void Nearest_note_with_cents(double hz, string expected) =>
        Assert.Equal(expected, Notes.Nearest(hz).ToString());

    [Fact]
    public void Wavelength_at_343_metres_per_second()
    {
        Assert.Equal(0.343, Notes.WavelengthMetres(1000), 6);
        Assert.Equal(17.15, Notes.WavelengthMetres(20), 6);
    }
}
