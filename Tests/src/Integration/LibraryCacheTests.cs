namespace Markwardt.SteamCurator.Tests;

public sealed class LibraryCacheTests : IDisposable
{
    private readonly TestStorage storage = new();
    private readonly LibraryCache cache;

    public LibraryCacheTests()
        => cache = Create();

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
                Info = [new() { AppId = 1, Name = "Alpha", TagIds = [5, 6], ReviewPercent = 90, ReviewCount = 10, ReviewLabel = "Positive", Traits = GameTraits.SinglePlayer | GameTraits.Adult }],
                Tags = [new() { Id = 5, Name = "Action" }]
            },
            TestContext.Current.CancellationToken);

        LibrarySnapshot saved = (await Create().Load("user", TestContext.Current.CancellationToken))!;

        Assert.Equal("CA", saved.Country);
        Assert.Equal(new OwnedGame { AppId = 1, Name = "Alpha", IsShared = true, Playtime = TimeSpan.FromMinutes(90), LastPlayed = played }, saved.Games.Single());
        Assert.Equal([2u], saved.Lists!.Wishlist);
        Assert.Equal([3u], saved.Lists.Ignored);
        Assert.Equal([5, 6], saved.Info.Single().TagIds);
        Assert.Equal("90% of 10", saved.Info.Single().RatingText);
        Assert.Equal(GameTraits.SinglePlayer | GameTraits.Adult, saved.Info.Single().Traits);
        Assert.Equal("Action", saved.Tags.Single().Name);
    }

    [Fact]
    public async Task KeepsWhenTheListsWereLastReadUntilTheyAreReadAgain()
    {
        DateTimeOffset read = new(2026, 1, 2, 3, 4, 5, TimeSpan.FromHours(-6));
        await cache.Save(new() { Account = "user" }, TestContext.Current.CancellationToken);
        Assert.Null((await cache.Load("user", TestContext.Current.CancellationToken))!.Refreshed);

        await cache.Save(new() { Account = "user", Refreshed = read }, TestContext.Current.CancellationToken);
        await cache.Save(new() { Account = "user" }, TestContext.Current.CancellationToken);

        LibrarySnapshot saved = (await Create().Load("user", TestContext.Current.CancellationToken))!;
        Assert.Equal(read, saved.Refreshed);
        Assert.Equal(read.Offset, saved.Refreshed!.Value.Offset);
    }

    [Fact]
    public async Task SavingBringsTheListsUpToDateAndKeepsWhatIsKnownOfGames()
    {
        await cache.Save(
            new()
            {
                Account = "user",
                Games = [new() { AppId = 1, Name = "Alpha" }, new() { AppId = 2, Name = "Beta" }],
                Lists = new() { Wishlist = [3, 4], Ignored = [5] },
                Info = [new() { AppId = 1, Name = "Alpha" }, new() { AppId = 2, Name = "Beta" }],
                Tags = [new() { Id = 5, Name = "Action" }]
            },
            TestContext.Current.CancellationToken);

        await cache.Save(
            new()
            {
                Account = "user",
                Games = [new() { AppId = 2, Name = "Beta II" }],
                Lists = new() { Wishlist = [4, 6], Ignored = [] },
                Info = [new() { AppId = 2, Name = "Beta II" }]
            },
            TestContext.Current.CancellationToken);

        LibrarySnapshot saved = (await cache.Load("user", TestContext.Current.CancellationToken))!;
        Assert.Equal("Beta II", saved.Games.Single().Name);
        Assert.Equal([4u, 6u], saved.Lists!.Wishlist.Order());
        Assert.Empty(saved.Lists.Ignored);
        Assert.Equal(["Alpha", "Beta II"], saved.Info.Select(x => x.Name).Order());
        Assert.Equal("Action", saved.Tags.Single().Name);
    }

    [Fact]
    public async Task ListsNotReadLeaveThoseSaved()
    {
        await cache.Save(new() { Account = "user" }, TestContext.Current.CancellationToken);
        Assert.Null((await cache.Load("user", TestContext.Current.CancellationToken))!.Lists);

        await cache.Save(new() { Account = "user", Lists = new() { Wishlist = [1], Ignored = [] } }, TestContext.Current.CancellationToken);
        await cache.Save(new() { Account = "user" }, TestContext.Current.CancellationToken);

        Assert.Equal([1u], (await cache.Load("user", TestContext.Current.CancellationToken))!.Lists!.Wishlist);
    }

    [Fact]
    public async Task EachAccountHasItsOwnLists()
    {
        await cache.Save(new() { Account = "user", Games = [new() { AppId = 1, Name = "Alpha" }] }, TestContext.Current.CancellationToken);

        Assert.Null(await cache.Load("other", TestContext.Current.CancellationToken));
        await cache.Save(new() { Account = "other" }, TestContext.Current.CancellationToken);

        Assert.Single((await cache.Load("user", TestContext.Current.CancellationToken))!.Games);
    }

    [Fact]
    public async Task EarlierListsAreMovedIntoTheDatabase()
    {
        await storage.Write("library.json", """{"Account":"User","Country":"CA","Games":[{"AppId":1,"Name":"Alpha"}],"Info":[{"AppId":1,"Name":"Alpha"}],"Tags":[]}""");

        LibrarySnapshot saved = (await cache.Load("user", TestContext.Current.CancellationToken))!;

        Assert.Equal("CA", saved.Country);
        Assert.Equal("Alpha", saved.Games.Single().Name);
        Assert.False(File.Exists(storage.PathOf("library.json")));
        Assert.Equal("Alpha", (await Create().Load("user", TestContext.Current.CancellationToken))!.Info.Single().Name);
    }

    [Fact]
    public async Task AnotherAccountsEarlierListsAreLeftForIt()
    {
        await storage.Write("library.json", """{"Account":"other","Country":"CA"}""");

        Assert.Null(await cache.Load("user", TestContext.Current.CancellationToken));

        Assert.Equal("CA", (await cache.Load("other", TestContext.Current.CancellationToken))!.Country);
    }

    [Fact]
    public async Task WhatWasSavedSinceIsNotReplacedByAnEarlierFile()
    {
        await cache.Save(new() { Account = "user", Country = "CA" }, TestContext.Current.CancellationToken);
        await storage.Write("library.json", """{"Account":"user","Country":"DE"}""");

        Assert.Equal("CA", (await cache.Load("user", TestContext.Current.CancellationToken))!.Country);
    }

    [Theory]
    [InlineData("not json")]
    [InlineData("null")]
    [InlineData("{}")]
    [InlineData("{\"Account\":\"user\",\"Games\":null}")]
    public async Task ADamagedEarlierFileLoadsAsNothingAndIsLeft(string content)
    {
        await storage.Write("library.json", content);

        Assert.Null(await cache.Load("user", TestContext.Current.CancellationToken));

        Assert.Equal(content, await storage.Read("library.json"));
    }

    [Fact]
    public async Task ADamagedDatabaseLoadsAsNothingAndFailsASaveWithoutBeingTouched()
    {
        string content = new('x', 200);
        await storage.Write("accounts/account-user.db", content);

        Assert.Null(await cache.Load("user", TestContext.Current.CancellationToken));
        await Assert.ThrowsAsync<InvalidDataException>(() => cache.Save(new() { Account = "user" }, TestContext.Current.CancellationToken));

        Assert.Equal(content, await storage.Read("accounts/account-user.db"));
    }

    public void Dispose()
        => storage.Dispose();

    private LibraryCache Create()
        => new(storage.Databases(), storage.Earlier());
}
