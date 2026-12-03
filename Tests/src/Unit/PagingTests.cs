namespace Markwardt.SteamCurator.Tests;

public sealed class PagingTests
{
    private readonly TestLibrary test = new();
    private readonly LibraryViewModel library;
    private readonly List<uint[]> described = [];

    public PagingTests()
    {
        for (uint appId = 1; appId <= 200; appId++)
        {
            test.Add(appId, $"Game {appId:000}");
        }

        test.Store.Setup(x => x.GetCards(It.IsAny<IReadOnlyCollection<uint>>(), It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .Callback((IReadOnlyCollection<uint> ids, string _, CancellationToken _) => described.Add([.. ids]))
            .ReturnsAsync((IReadOnlyCollection<uint> ids, string _, CancellationToken _) => ids
                .Select(id => new StoreGameDetails { Game = new() { AppId = id, Name = $"Game {id:000}" }, ShortDescription = $"About {id}" })
                .ToList());
        test.Store.Setup(x => x.Search(It.IsAny<string>(), It.IsAny<IReadOnlyCollection<int>>(), It.IsAny<IReadOnlyCollection<int>>(), It.IsAny<GameTraits>(), It.IsAny<int>(), It.IsAny<int>(), It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((string _, IReadOnlyCollection<int> _, IReadOnlyCollection<int> _, GameTraits _, int start, int count, string _, CancellationToken _) =>
                new StoreSearchPage { AppIds = Ids(start + 1, Math.Min(count, 200 - start)), Total = 200 });
        library = test.Create();
    }

    [Fact]
    public async Task OnlyTheShownPageIsLoaded()
    {
        await Open(60);

        Assert.Equal(60, library.Games.Count);
        Assert.Equal("60 games", library.Summary);
        Assert.Equal("Page 1 of 3", library.Pager.Text);
        Assert.Equal(Ids(1, 24), Shown());
        Assert.Equal(Ids(1, 24), described.Single());
        Assert.Equal("About 1", library.Page.Cards[0].Description);
        Assert.False(library.Pager.PreviousCommand.CanExecute(null));

        library.Pager.NextCommand.Execute(null);
        library.Pager.NextCommand.Execute(null);

        Assert.Equal(Ids(49, 12), Shown());
        Assert.False(library.Pager.NextCommand.CanExecute(null));
        Assert.Equal(3, described.Count);

        // A page seen before is not asked about again.
        library.Pager.FirstCommand.Execute(null);
        Assert.Equal("About 1", library.Page.Cards[0].Description);
        Assert.Equal(3, described.Count);
    }

    [Fact]
    public async Task ChangingTheListOrItsFiltersStartsAtTheFirstPage()
    {
        test.Wishlist.AddRange(Ids(101, 30));
        await Open(60);
        library.Pager.NextCommand.Execute(null);

        library.ShowCommand.Execute(GameList.Wishlist);

        Assert.Equal("Page 1 of 2", library.Pager.Text);
        library.Pager.NextCommand.Execute(null);
        library.NameFilter = "Game 1";
        Assert.False(library.Pager.IsNeeded && library.Pager.Page > 0);
        Assert.Equal(0, library.Pager.Page);
    }

    [Fact]
    public async Task TurningPagesDoesNotShiftThemAfterAGameIsTakenOffTheList()
    {
        test.Wishlist.AddRange(Ids(101, 30));
        await Open(0);
        library.ShowCommand.Execute(GameList.Wishlist);
        uint[] first = Shown();

        await library.Page.Cards[3].Entry.ToggleWishlistCommand.ExecuteAsync(null);
        library.Pager.NextCommand.Execute(null);
        Assert.Equal(6, library.Page.Cards.Count);
        library.Pager.PreviousCommand.Execute(null);

        Assert.Equal(first, Shown());
    }

    [Fact]
    public async Task ARefreshStaysOnThePageUnlessItNoLongerExists()
    {
        await Open(60);
        library.Pager.NextCommand.Execute(null);
        library.Pager.NextCommand.Execute(null);
        ObservableCollection<IGameCard> cards = library.Page.Cards;
        IGameCard first = cards[0];

        test.Resumes(test.SignIn(Owned(55)));
        await library.RefreshCommand.ExecuteAsync(null);
        Assert.Same(cards, library.Page.Cards);
        Assert.Same(first, library.Page.Cards[0]);
        Assert.Equal(7, library.Page.Cards.Count);

        test.Resumes(test.SignIn(Owned(30)));
        await library.RefreshCommand.ExecuteAsync(null);
        Assert.Equal("Page 2 of 2", library.Pager.Text);
        Assert.Equal(Ids(25, 6), Shown());
    }

    [Fact]
    public async Task AGameTheStoreKnowsNothingAboutStillHasACard()
    {
        test.Store.Setup(x => x.GetCards(It.IsAny<IReadOnlyCollection<uint>>(), It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync([]);

        await Open(2);

        Assert.Equal(Ids(1, 2), Shown());
        Assert.Empty(library.Page.Cards[0].Description);
        Assert.Null(library.Page.ErrorMessage);
    }

    [Fact]
    public async Task AllGamesAreReadFromTheStoreAsTheirPagesAreReached()
    {
        // Enough ignored games that one request cannot fill the second page.
        test.Ignored.AddRange(Ids(1, 10));
        await Open(0);

        library.ShowCommand.Execute(GameList.All);
        await library.Searching;

        Assert.Equal(Ids(11, 24), Shown());
        Assert.Equal("200 games", library.Summary);
        Assert.Equal("Page 1 of 8", library.Pager.Text);
        Assert.Equal(1, Searches());

        library.Pager.NextCommand.Execute(null);
        await library.Searching;

        Assert.Equal(Ids(35, 24), Shown());
        Assert.Equal(2, Searches());
        library.Pager.PreviousCommand.Execute(null);
        Assert.Equal(Ids(11, 24), Shown());
        library.ShowCommand.Execute(GameList.Owned);
        library.ShowCommand.Execute(GameList.All);
        Assert.Equal(Ids(11, 24), Shown());
        Assert.Equal(2, Searches());
    }

    [Fact]
    public async Task NoFurtherPageCanBeTurnedToWhileOneIsBeingReadAndGoingBackAbandonsIt()
    {
        await Open(0);
        library.ShowCommand.Execute(GameList.All);
        await library.Searching;
        library.Pager.NextCommand.Execute(null);
        await library.Searching;
        test.Store.Setup(x => x.Search(It.IsAny<string>(), It.IsAny<IReadOnlyCollection<int>>(), It.IsAny<IReadOnlyCollection<int>>(), It.IsAny<GameTraits>(), It.IsAny<int>(), It.IsAny<int>(), It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .Returns(async (string _, IReadOnlyCollection<int> _, IReadOnlyCollection<int> _, GameTraits _, int _, int _, string _, CancellationToken cancellation) =>
            {
                await Task.Delay(Timeout.Infinite, cancellation);
                return new StoreSearchPage { AppIds = [], Total = 0 };
            });
        library.Pager.NextCommand.Execute(null);
        library.Pager.NextCommand.Execute(null);

        // The fourth page needs a request, so the third stays up meanwhile.
        library.Pager.NextCommand.Execute(null);
        Assert.NotNull(library.Status);
        Assert.Equal(1, library.Pager.Page);
        Assert.False(library.Pager.NextCommand.CanExecute(null));

        library.Pager.PreviousCommand.Execute(null);
        await library.Searching;

        Assert.Null(library.Status);
        Assert.Equal(Ids(1, 24), Shown());
        Assert.True(library.Pager.NextCommand.CanExecute(null));
    }

    [Fact]
    public async Task AFailureToReadFurtherKeepsThePageAndCanBeRetried()
    {
        await Open(0);
        library.ShowCommand.Execute(GameList.All);
        await library.Searching;
        library.Pager.NextCommand.Execute(null);
        test.Store.SetupSequence(x => x.Search(It.IsAny<string>(), It.IsAny<IReadOnlyCollection<int>>(), It.IsAny<IReadOnlyCollection<int>>(), It.IsAny<GameTraits>(), It.IsAny<int>(), It.IsAny<int>(), It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new SteamStoreException("Busy."))
            .ReturnsAsync(new StoreSearchPage { AppIds = Ids(51, 50), Total = 200 });

        library.Pager.NextCommand.Execute(null);
        await library.Searching;

        Assert.Equal("Busy.", library.ErrorMessage);
        Assert.Equal(1, library.Pager.Page);
        Assert.True(library.CanRetry);

        library.RetryCommand.Execute(null);
        await library.Searching;

        Assert.Equal(2, library.Pager.Page);
        Assert.Equal(Ids(49, 24), Shown());
        Assert.False(library.CanRetry);
    }

    private Task Open(int owned)
    {
        test.Resumes(test.SignIn(Owned(owned)));
        return library.Open(test.Session);
    }

    private OwnedGame[] Owned(int count)
        => [.. Ids(1, count).Select(x => new OwnedGame { AppId = x, Name = $"Game {x:000}" })];

    private uint[] Ids(int first, int count)
        => [.. Enumerable.Range(first, count).Select(x => (uint)x)];

    private uint[] Shown()
        => [.. library.Page.Cards.Select(x => x.Entry.AppId)];

    private int Searches()
        => test.Store.Invocations.Count(x => x.Method.Name == nameof(ISteamStore.Search));
}
