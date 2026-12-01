namespace Headroom.Core.Training;

/// <summary>
/// Small deterministic random generator (mulberry32), so a session can be reproduced from its seed
/// (ADR-0007). <see cref="System.Random"/> with a seed is not guaranteed to give the same sequence
/// across .NET versions; this is, and it is easy to port if a seed ever has to be replayed elsewhere.
/// </summary>
public sealed class SeededRandom(uint seed)
{
    private uint _state = seed;

    public uint NextUInt()
    {
        unchecked
        {
            _state += 0x6D2B79F5;
            var t = _state;
            t = (t ^ (t >> 15)) * (t | 1);
            t ^= t + ((t ^ (t >> 7)) * (t | 61));
            return t ^ (t >> 14);
        }
    }

    /// <summary>Uniform in [0, 1).</summary>
    public double NextDouble() => NextUInt() / 4294967296.0;

    /// <summary>Uniform integer in [0, <paramref name="maxExclusive"/>).</summary>
    public int Next(int maxExclusive)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(maxExclusive);
        return (int)(NextDouble() * maxExclusive);
    }
}
