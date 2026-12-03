namespace Markwardt.SteamCurator.Tests;

public sealed class LibraryCacheTests : IDisposable
{
    private readonly string directory = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName());
    private readonly LibraryCache cache;

    public LibraryCacheTests()
        => cache = new(directory);

    [Fact]
    public async Task KeepsAnAccountsListsBetweenRuns()
    {
        DateTimeOffset played = new(2026, 1, 2, 3, 4, 5, TimeSpan.Zero);
        await cache.Save(
            new()
            {
                Account = "User",
                Country = "CA",
                Games = [new() { AppId = 1, Name = "Alpha", IsShared = true, Playtime = TimeSpan.FromMinutes(90), LastPlayed = played }],
                Lists = new() { Wishlist = [2], Ignored = [3] },
                Info = [new() { AppId = 1, Name = "Alpha", TagIds = [5, 6], ReviewPercent = 90, ReviewCount = 10, ReviewLabel = "Positive", Traits = GameTraits.SinglePlayer | GameTraits.AdultOnly }],
                Tags = [new() { Id = 5, Name = "Action" }]
            },
            TestContext.Current.CancellationToken);

        LibrarySnapshot saved = (await new LibraryCache(directory).Load("user", TestContext.Current.CancellationToken))!;

        Assert.Equal("CA", saved.Country);
        Assert.Equal(new OwnedGame { AppId = 1, Name = "Alpha", IsShared = true, Playtime = TimeSpan.FromMinutes(90), LastPlayed = played }, saved.Games.Single());
        Assert.Equal([2u], saved.Lists!.Wishlist);
        Assert.Equal([3u], saved.Lists.Ignored);
        Assert.Equal([5, 6], saved.Info.Single().TagIds);
        Assert.Equal("90% of 10", saved.Info.Single().RatingText);
        Assert.Equal(GameTraits.SinglePlayer | GameTraits.AdultOnly, saved.Info.Single().Traits);
        Assert.Equal("Action", saved.Tags.Single().Name);
    }

    [Fact]
    public async Task AnotherAccountsListsAreNotLoaded()
    {
        await cache.Save(new() { Account = "user" }, TestContext.Current.CancellationToken);

        Assert.Null(await cache.Load("other", TestContext.Current.CancellationToken));
    }

    [Theory]
    [InlineData("not json")]
    [InlineData("null")]
    [InlineData("{}")]
    [InlineData("{\"Account\":\"user\",\"Games\":null}")]
    public async Task ADamagedFileLoadsAsNothing(string content)
    {
        Directory.CreateDirectory(directory);
        await File.WriteAllTextAsync(Path.Combine(directory, "library.json"), content, TestContext.Current.CancellationToken);

        Assert.Null(await cache.Load("user", TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task DeletingRemovesTheListsAndIsSafeWithNothingSaved()
    {
        await cache.Delete(TestContext.Current.CancellationToken);
        await cache.Save(new() { Account = "user" }, TestContext.Current.CancellationToken);

        await cache.Delete(TestContext.Current.CancellationToken);

        Assert.Null(await cache.Load("user", TestContext.Current.CancellationToken));
        Assert.Empty(Directory.GetFiles(directory));
    }

    public void Dispose()
    {
        if (Directory.Exists(directory))
        {
            Directory.Delete(directory, true);
        }
    }
}
