namespace Markwardt.SteamCurator.Tests;

public sealed class PictureCacheTests : IDisposable
{
    private readonly TestStorage storage = new();
    private readonly TestClock clock = new();
    private readonly AccountDatabases databases;
    private readonly PictureCache cache;

    public PictureCacheTests()
    {
        databases = storage.Databases();
        cache = new(databases, 100, clock);
    }

    [Fact]
    public async Task KeepsPicturesForEachAccount()
    {
        Assert.Null(cache.Account);
        databases.Use("user");
        Assert.Equal("user", cache.Account);

        await Save("a", 3);

        Assert.Equal(new byte[3], await Load("a"));
        Assert.Null(await Load("b"));
        Assert.Null(await cache.Load("other", "a", TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task PastTheLimitThoseLongestUnusedAreDropped()
    {
        await Save("a", 40);
        clock.Now = clock.Now.AddHours(2);
        await Save("b", 40);
        clock.Now = clock.Now.AddHours(2);

        // Used again, so that it is no longer the longest unused.
        Assert.NotNull(await Load("a"));
        clock.Now = clock.Now.AddHours(2);
        await Save("c", 40);

        Assert.NotNull(await Load("a"));
        Assert.Null(await Load("b"));
        Assert.NotNull(await Load("c"));
    }

    [Fact]
    public async Task SeveralMakeRoomForALargeOne()
    {
        await Save("a", 30);
        await Save("b", 30);
        await Save("c", 30);

        await Save("d", 80);

        Assert.Null(await Load("a"));
        Assert.Null(await Load("b"));
        Assert.Null(await Load("c"));
        Assert.NotNull(await Load("d"));
    }

    [Fact]
    public async Task APictureLargerThanTheLimitIsNotKept()
    {
        await Save("a", 40);

        await Save("b", 101);

        Assert.NotNull(await Load("a"));
        Assert.Null(await Load("b"));
    }

    [Fact]
    public async Task ADamagedDatabaseCostsOnlyWhatWouldHaveBeenKept()
    {
        await storage.Write("accounts/account-user.db", new('x', 200));

        await Save("a", 3);

        Assert.Null(await Load("a"));
    }

    public void Dispose()
        => storage.Dispose();

    private Task Save(string url, int size)
        => cache.Save("user", url, new byte[size], TestContext.Current.CancellationToken);

    private Task<byte[]?> Load(string url)
        => cache.Load("user", url, TestContext.Current.CancellationToken);
}
