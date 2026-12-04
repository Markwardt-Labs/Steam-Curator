namespace Markwardt.SteamCurator.Tests;

/// <summary>A clock that only moves when told to.</summary>
internal sealed class TestClock : TimeProvider
{
    /// <summary>Gets or sets the time.</summary>
    public DateTimeOffset Now { get; set; } = new(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);

    /// <inheritdoc />
    public override DateTimeOffset GetUtcNow()
        => Now;
}
