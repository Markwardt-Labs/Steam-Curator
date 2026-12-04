namespace Markwardt.SteamCurator.Tests;

public sealed class CardCacheTests : IDisposable
{
    private readonly TestStorage storage = new();
    private readonly AccountDatabases databases;
    private readonly CardCache cache;

    public CardCacheTests()
    {
        databases = storage.Databases();
        databases.Use("user");
        cache = new(databases);
    }

    [Fact]
    public async Task KeepsWhatTheStoreSaidForTheAccountInUse()
    {
        await cache.Save([Card(1, "First")], TestContext.Current.CancellationToken);
        await cache.Save([Card(1, "Second"), Card(2, "Other")], TestContext.Current.CancellationToken);

        IReadOnlyDictionary<uint, StoreGameDetails> saved = await cache.Load([1, 2, 3], TestContext.Current.CancellationToken);

        Assert.Equal([1u, 2u], saved.Keys.Order());
        Assert.Equal("Second", saved[1].ShortDescription);
        Assert.Equal("Game 1", saved[1].Game.Name);
        Assert.Equal(["a", "b"], saved[1].ScreenshotUrls);
        Assert.Equal("header", saved[1].HeaderUrl);

        databases.Use("other");
        Assert.Empty(await cache.Load([1], TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task WithNoAccountNothingIsKept()
    {
        databases.Close();

        await cache.Save([Card(1, "First")], TestContext.Current.CancellationToken);

        Assert.Empty(await cache.Load([1], TestContext.Current.CancellationToken));
        Assert.False(Directory.Exists(storage.Folder));
    }

    [Fact]
    public async Task ACardThatCannotBeReadIsTakenAsNotKept()
    {
        await cache.Save([Card(1, "First"), Card(2, "Other")], TestContext.Current.CancellationToken);
        await databases.Run("user", x => x.Execute("UPDATE cards SET json = 'not json' WHERE app_id = 1"), TestContext.Current.CancellationToken);

        Assert.Equal([2u], (await cache.Load([1, 2], TestContext.Current.CancellationToken)).Keys);
    }

    [Fact]
    public async Task ADamagedDatabaseCostsOnlyWhatWouldHaveBeenKept()
    {
        await storage.Write("accounts/account-user.db", new('x', 200));

        await cache.Save([Card(1, "First")], TestContext.Current.CancellationToken);

        Assert.Empty(await cache.Load([1], TestContext.Current.CancellationToken));
    }

    public void Dispose()
        => storage.Dispose();

    private StoreGameDetails Card(uint appId, string description)
        => new()
        {
            Game = new() { AppId = appId, Name = $"Game {appId}" },
            ShortDescription = description,
            HeaderUrl = "header",
            ScreenshotUrls = ["a", "b"]
        };
}
