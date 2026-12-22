namespace Markwardt.SteamCurator.Tests;

public sealed class SizeCacheTests : IDisposable
{
    private readonly TestStorage storage = new();
    private readonly TestClock clock = new();
    private readonly AccountDatabases databases;
    private readonly SizeCache cache;

    public SizeCacheTests()
    {
        databases = storage.Databases();
        databases.Use("user");
        cache = new(databases, clock);
    }

    [Fact]
    public async Task KeepsSizesForTheAccountInUseAndTellsWhenTheyAreAWeekOld()
    {
        await cache.Save(new Dictionary<uint, long> { [1] = 9_600_000_000, [2] = 0 }, TestContext.Current.CancellationToken);

        IReadOnlyDictionary<uint, (long Bytes, bool IsRecent)> kept = await cache.Load([1, 2, 3], TestContext.Current.CancellationToken);

        Assert.Equal((9_600_000_000, true), kept[1]);
        Assert.Equal((0, true), kept[2]);
        Assert.False(kept.ContainsKey(3));
        clock.Now += TimeSpan.FromDays(8);
        Assert.Equal((9_600_000_000, false), (await cache.Load([1], TestContext.Current.CancellationToken))[1]);
        await cache.Save(new Dictionary<uint, long> { [1] = 5 }, TestContext.Current.CancellationToken);
        Assert.Equal((5, true), (await cache.Load([1], TestContext.Current.CancellationToken))[1]);
        databases.Use("other");
        Assert.Empty(await cache.Load([1], TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task WithNoAccountInUseNothingIsKept()
    {
        databases.Close();

        await cache.Save(new Dictionary<uint, long> { [1] = 5 }, TestContext.Current.CancellationToken);

        Assert.Empty(await cache.Load([1], TestContext.Current.CancellationToken));
    }

    public void Dispose()
    {
        databases.Close();
        storage.Dispose();
    }
}
