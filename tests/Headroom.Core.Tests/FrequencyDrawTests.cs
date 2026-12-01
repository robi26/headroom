using Headroom.Core.Frequencies;
using Headroom.Core.Training;

namespace Headroom.Core.Tests;

public class FrequencyDrawTests
{
    [Fact]
    public void Draws_stay_in_range_and_keep_their_distance_after_rounding()
    {
        var random = new SeededRandom(1);
        for (var i = 0; i < 2000; i++)
        {
            var hz = FrequencyDraw.LogUniformAvoiding(random, 100, 6400, [800], 2);

            Assert.InRange(hz, 100, 6400);
            Assert.True(FrequencyMath.OctaveDistance(hz, 800) >= 2, $"{hz}");
        }
    }

    [Fact]
    public void Both_sides_of_an_avoided_frequency_are_used_by_their_size()
    {
        var random = new SeededRandom(2);
        // 100-6400 Hz is six octaves; around 800 Hz, 1 octave is left below and 1 above (after a 2-octave gap each side).
        var draws = Enumerable.Range(0, 4000).Select(_ => FrequencyDraw.LogUniformAvoiding(random, 100, 6400, [800], 2)).ToList();

        var below = draws.Count(hz => hz < 800);
        Assert.InRange(below, 1700, 2300);
    }

    [Fact]
    public void No_room_is_an_error_not_a_bad_draw()
    {
        Assert.Throws<ArgumentException>(() => FrequencyDraw.LogUniformAvoiding(new SeededRandom(1), 200, 800, [400], 2));
    }
}
