namespace Headroom.Web.Tests.Fakes;

/// <summary>A clock tests move by hand. Timers (Task.Delay) still use real time, so long timeouts never fire in a test.</summary>
public sealed class ManualClock : TimeProvider
{
    public DateTimeOffset Now { get; set; } = new(2026, 12, 1, 12, 0, 0, TimeSpan.Zero);

    public override DateTimeOffset GetUtcNow() => Now;

    public void Advance(double seconds) => Now += TimeSpan.FromSeconds(seconds);
}
