namespace Markwardt.SteamCurator.Tests;

public sealed class PurchaseTests
{
    private readonly TestLibrary test = new();
    private readonly LibraryViewModel library;
    private readonly OwnedGame alpha = new() { AppId = 1, Name = "Alpha" };
    private readonly OwnedGame epsilon = new() { AppId = 5, Name = "Epsilon" };
    private int reads;

    public PurchaseTests()
    {
        test.Add(1, "Alpha");
        test.Add(5, "Epsilon");
        test.Sell(5, 9.99m);
        test.Wishlist.Add(5);
        test.Resumes(test.SignIn(alpha));
        library = test.Create(TimeSpan.FromMilliseconds(20));
    }

    [Fact]
    public async Task ABoughtGameShowsAsOwnedWhenTheWindowReturnsFromItsStorePage()
    {
        IGameEntry entry = await OpenEpsilon();
        Reads([alpha, epsilon]);
        test.Wishlist.Clear();
        Assert.False(entry.IsOwned);
        entry.Info = entry.Info! with { PriceText = "$9.99" };
        Assert.True(entry.HasPrice);

        await Visit(entry);
        library.Reactivate();
        await Eventually(() => entry.IsOwned);

        Assert.Equal("Install", entry.LaunchText);
        Assert.False(entry.HasPrice);
        await Eventually(() => !entry.IsWishlisted);
        Assert.Equal(1, reads);
        test.Cache.Verify(x => x.Save(It.Is<LibrarySnapshot>(snapshot => snapshot.Games.Any(game => game.AppId == 5)), It.IsAny<CancellationToken>()), Times.AtLeastOnce);
    }

    [Fact]
    public async Task NothingIsReadWhenTheWindowReturnsWithoutAStoreVisit()
    {
        await OpenEpsilon();
        Reads([alpha, epsilon]);

        library.Reactivate();
        await Task.Delay(100, TestContext.Current.CancellationToken);

        Assert.Equal(0, reads);
    }

    [Fact]
    public async Task AnOwnedGamesStorePageIsNotWaitedOn()
    {
        await OpenEpsilon();
        Reads([alpha, epsilon]);
        IGameEntry entry = library.Games.Single();
        entry.Owned = epsilon;

        await Visit(entry);
        library.Reactivate();
        await Task.Delay(100, TestContext.Current.CancellationToken);

        Assert.Equal(0, reads);
    }

    [Fact]
    public async Task APurchaseThatShowsLateIsFoundByLookingAgain()
    {
        IGameEntry entry = await OpenEpsilon();
        int calls = 0;
        test.Library.Setup(x => x.ReadOwned(test.Session, It.IsAny<CancellationToken>()))
            .ReturnsAsync(() => ++calls < 3 ? [alpha] : [alpha, epsilon]);

        await Visit(entry);
        library.Reactivate();
        await Eventually(() => entry.IsOwned);

        Assert.Equal(3, calls);
    }

    [Fact]
    public async Task WhenNothingWasBoughtTheLooksStopAndTheNextReturnLooksAgainAndNothingIsRemoved()
    {
        IGameEntry entry = await OpenEpsilon();
        Reads([]);

        await Visit(entry);
        library.Reactivate();
        await Eventually(() => reads == 3);
        await Task.Delay(100, TestContext.Current.CancellationToken);
        Assert.Equal(3, reads);

        library.Reactivate();
        await Eventually(() => reads == 6);

        Assert.False(entry.IsOwned);
        library.Show(GameOwnership.Owned);
        Assert.Equal(["Alpha"], library.Games.Select(x => x.Name));
    }

    [Fact]
    public async Task AFailedLookIsTriedAgainWithoutAnyMessage()
    {
        IGameEntry entry = await OpenEpsilon();
        int calls = 0;
        test.Library.Setup(x => x.ReadOwned(test.Session, It.IsAny<CancellationToken>()))
            .Returns(() => ++calls == 1 ? Task.FromException<IReadOnlyList<OwnedGame>>(new SteamLibraryException("Down.")) : Task.FromResult<IReadOnlyList<OwnedGame>>([alpha, epsilon]));

        await Visit(entry);
        library.Reactivate();
        await Eventually(() => entry.IsOwned);

        Assert.Null(library.ErrorMessage);
    }

    [Fact]
    public async Task ARejectedSessionIsReportedAsWhenRefreshing()
    {
        IGameEntry entry = await OpenEpsilon();
        string? rejected = null;
        library.SessionRejected += message => rejected = message;
        test.Library.Setup(x => x.ReadOwned(test.Session, It.IsAny<CancellationToken>()))
            .ThrowsAsync(SteamLibraryException.FromSessionResult(EResult.InvalidPassword));

        await Visit(entry);
        library.Reactivate();
        await Eventually(() => rejected is not null);

        Assert.False(entry.IsOwned);
    }

    [Fact]
    public async Task TheStorePageOpenedFromTheDetailsScreenAlsoWaitsOnAPurchase()
    {
        IGameEntry entry = await OpenEpsilon();
        Reads([alpha, epsilon]);
        entry.OpenCommand.Execute(null);

        library.Details!.StoreOpened();
        library.Reactivate();
        await Eventually(() => entry.IsOwned);

        Assert.Equal(1, reads);
    }

    [Fact]
    public async Task AnInstalledGameThatIsNotOwnedMakesOneLookWhateverTheStoreVisits()
    {
        IGameEntry entry = await OpenEpsilon();
        Reads([alpha, epsilon]);

        test.Steam = new() { IsFound = true, Games = new Dictionary<uint, InstalledGame> { [5] = new() { AppId = 5, Path = "/games/five", SizeOnDisk = 10 } } };
        await Eventually(() => entry.IsOwned);
        await Task.Delay(150, TestContext.Current.CancellationToken);

        Assert.Equal(1, reads);
    }

    [Fact]
    public async Task AnInstalledGameIsLookedForOnceEvenWhenItIsNotFound()
    {
        await OpenEpsilon();
        Reads([alpha]);

        test.Steam = new() { IsFound = true, Games = new Dictionary<uint, InstalledGame> { [5] = new() { AppId = 5, Path = "/games/five", SizeOnDisk = 10 } } };
        await Eventually(() => reads == 1);
        test.Steam = new() { IsFound = true, Games = new Dictionary<uint, InstalledGame> { [5] = new() { AppId = 5, Path = "/games/five", SizeOnDisk = 20 } } };
        await Task.Delay(150, TestContext.Current.CancellationToken);

        Assert.Equal(1, reads);
    }

    private async Task<IGameEntry> OpenEpsilon()
    {
        await library.Open(test.Session);
        library.Show(GameOwnership.Backburner);
        return library.Games.Single(x => x.AppId == 5);
    }

    private Task Visit(IGameEntry entry)
        => ((IGameActions)library).Steam(entry, SteamAction.ShowStore);

    private void Reads(IReadOnlyList<OwnedGame> games)
        => test.Library.Setup(x => x.ReadOwned(test.Session, It.IsAny<CancellationToken>()))
            .ReturnsAsync(() =>
            {
                reads++;
                return games;
            });

    private async Task Eventually(Func<bool> condition)
    {
        for (int attempt = 0; attempt < 200 && !condition(); attempt++)
        {
            await Task.Delay(25, TestContext.Current.CancellationToken);
        }

        Assert.True(condition());
    }
}
