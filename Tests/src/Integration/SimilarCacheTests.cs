namespace Markwardt.SteamCurator.Tests;

public sealed class SimilarCacheTests : IDisposable
{
    private readonly TestStorage storage = new();
    private readonly TestClock clock = new();
    private readonly AccountDatabases databases;
    private readonly SimilarCache cache;

    public SimilarCacheTests()
    {
        databases = storage.Databases();
        databases.Use("user");
        cache = new(databases, clock);
    }

    [Fact]
    public async Task KeepsTheSimilarGamesInTheirOrderForTheAccountInUse()
    {
        await cache.Save(1, "US", 200, string.Empty, [Game(5), Game(3), Game(9)], TestContext.Current.CancellationToken);

        IReadOnlyList<StoreGame>? saved = await cache.Load(1, "US", 200, string.Empty, TestContext.Current.CancellationToken);

        Assert.NotNull(saved);
        Assert.Equal([5u, 3u, 9u], saved.Select(x => x.AppId));
        Assert.Equal([7, 8], saved[0].TagIds);
        Assert.Equal("Game 5", saved[0].Name);
        databases.Use("other");
        Assert.Null(await cache.Load(1, "US", 200, string.Empty, TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task ListsDifferByCountryCountAndWhatTheyWereNarrowedBy()
    {
        await cache.Save(1, "US", 200, string.Empty, [Game(5)], TestContext.Current.CancellationToken);

        Assert.Null(await cache.Load(1, "GB", 200, string.Empty, TestContext.Current.CancellationToken));
        Assert.Null(await cache.Load(1, "US", 500, string.Empty, TestContext.Current.CancellationToken));
        Assert.Null(await cache.Load(1, "US", 200, "1|", TestContext.Current.CancellationToken));
        Assert.Null(await cache.Load(2, "US", 200, string.Empty, TestContext.Current.CancellationToken));
        Assert.NotNull(await cache.Load(1, "US", 200, string.Empty, TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task SavingAgainReplacesTheList()
    {
        await cache.Save(1, "US", 200, string.Empty, [Game(5), Game(6)], TestContext.Current.CancellationToken);
        await cache.Save(1, "US", 200, string.Empty, [Game(7)], TestContext.Current.CancellationToken);

        Assert.Equal([7u], (await cache.Load(1, "US", 200, string.Empty, TestContext.Current.CancellationToken))!.Select(x => x.AppId));
    }

    [Fact]
    public async Task AListIsKeptForThreeDays()
    {
        await cache.Save(1, "US", 200, string.Empty, [Game(5)], TestContext.Current.CancellationToken);

        clock.Now += TimeSpan.FromDays(3) - TimeSpan.FromMinutes(1);
        Assert.NotNull(await cache.Load(1, "US", 200, string.Empty, TestContext.Current.CancellationToken));
        Assert.Equal(1, (await cache.Count("US", TestContext.Current.CancellationToken)).Lists);

        clock.Now += TimeSpan.FromMinutes(2);
        Assert.Null(await cache.Load(1, "US", 200, string.Empty, TestContext.Current.CancellationToken));
        Assert.Equal(0, (await cache.Count("US", TestContext.Current.CancellationToken)).Lists);
    }

    [Fact]
    public async Task CountsHowManyListsEachGameIsInLeavingOutNarrowedAndOtherCountriesLists()
    {
        await cache.Save(1, "US", 200, string.Empty, [Game(5), Game(6)], TestContext.Current.CancellationToken);
        await cache.Save(2, "US", 200, string.Empty, [Game(5), Game(7)], TestContext.Current.CancellationToken);
        await cache.Save(3, "US", 200, "1|", [Game(5), Game(8)], TestContext.Current.CancellationToken);
        await cache.Save(4, "GB", 200, string.Empty, [Game(5), Game(9)], TestContext.Current.CancellationToken);

        SimilarFrequencies counted = await cache.Count("US", TestContext.Current.CancellationToken);

        Assert.Equal(2, counted.Lists);
        Assert.Equal(new Dictionary<uint, int> { [5] = 2, [6] = 1, [7] = 1 }, counted.Games);
    }

    [Fact]
    public async Task WithNoAccountNothingIsKept()
    {
        databases.Close();

        await cache.Save(1, "US", 200, string.Empty, [Game(5)], TestContext.Current.CancellationToken);

        Assert.Null(await cache.Load(1, "US", 200, string.Empty, TestContext.Current.CancellationToken));
        Assert.Equal(0, (await cache.Count("US", TestContext.Current.CancellationToken)).Lists);
        Assert.False(Directory.Exists(storage.Folder));
    }

    [Fact]
    public async Task AListThatCannotBeReadIsTakenAsNotKept()
    {
        await cache.Save(1, "US", 200, string.Empty, [Game(5)], TestContext.Current.CancellationToken);
        await databases.Run("user", x => x.Execute("UPDATE similar SET json = 'not json'"), TestContext.Current.CancellationToken);

        Assert.Null(await cache.Load(1, "US", 200, string.Empty, TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task ADamagedDatabaseCostsOnlyWhatWouldHaveBeenKept()
    {
        await storage.Write("accounts/account-user.db", new('x', 200));

        await cache.Save(1, "US", 200, string.Empty, [Game(5)], TestContext.Current.CancellationToken);

        Assert.Null(await cache.Load(1, "US", 200, string.Empty, TestContext.Current.CancellationToken));
        Assert.Equal(0, (await cache.Count("US", TestContext.Current.CancellationToken)).Lists);
    }

    public void Dispose()
        => storage.Dispose();

    private StoreGame Game(uint appId)
        => new() { AppId = appId, Name = $"Game {appId}", TagIds = [7, 8] };
}
