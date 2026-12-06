namespace Markwardt.SteamCurator.Tests;

public sealed class LoadingMoreTests
{
    private readonly TestLibrary test = new();
    private readonly LibraryViewModel library;
    private readonly List<uint[]> described = [];

    public LoadingMoreTests()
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
        test.Store.Setup(x => x.Search(It.IsAny<StoreSearchQuery>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((StoreSearchQuery query, CancellationToken _) =>
                new StoreSearchPage { AppIds = Ids(query.Start + 1, Math.Min(query.Count, 200 - query.Start)), Total = 200 });
        test.Defaults = new() { IncludedOwnership = TestOwnership.InLibrary };
        library = test.Create();
    }

    // Until a view says otherwise a row holds six cards, so four rows are 24 and two more are 12.
    [Fact]
    public async Task TheRecommendationsHaveTheirOwnDetailsSwitchThatStartsOn()
    {
        await Open(10);
        library.IsDetailed = false;
        Assert.True(library.Recommendations.Page.IsDetailed);
        List<string?> changed = [];
        library.PropertyChanged += (_, args) => changed.Add(args.PropertyName);

        library.ToggleRecommendationsCommand.Execute(null);

        Assert.True(library.IsDetailed);
        Assert.Contains(nameof(library.IsDetailed), changed);

        library.IsDetailed = false;

        Assert.False(library.Recommendations.Page.IsDetailed);
        Assert.False(library.Page.IsDetailed);
        Assert.False(((IViewHost)library).IsDetailed);

        library.IsDetailed = true;
        library.ShowCommand.Execute(GameList.All);

        Assert.False(library.IsDetailed);
        Assert.True(library.Recommendations.Page.IsDetailed);
    }

    [Fact]
    public async Task FourRowsAreLoadedAndTwoMoreEachTimeTheirEndIsReached()
    {
        await Open(45);

        Assert.Equal(45, library.Games.Count);
        Assert.Equal(Ids(1, 24), Shown());
        Assert.Equal(Ids(1, 24), described.SelectMany(x => x));
        Assert.Equal("About 1", library.Page.Cards[0].Description);
        ObservableCollection<IGameCard> cards = library.Page.Cards;
        IGameCard first = cards[0];

        ReachEnd();
        Assert.Equal(Ids(1, 36), Shown());
        ReachEnd();
        Assert.Equal(Ids(1, 45), Shown());
        ReachEnd();

        Assert.Equal(Ids(1, 45), Shown());
        Assert.Equal(Ids(1, 45), described.SelectMany(x => x));
        Assert.Same(cards, library.Page.Cards);
        Assert.Same(first, cards[0]);
    }

    [Fact]
    public async Task AnotherWidthKeepsTheFirstRowsAtFourAndNeverTakesAwayWhatWasScrolledTo()
    {
        await Open(100);

        library.Page.Rows.Fit(3);
        Assert.Equal(Ids(1, 12), Shown());
        library.Page.Rows.Fit(5);
        Assert.Equal(Ids(1, 20), Shown());

        ReachEnd();
        Assert.Equal(Ids(1, 30), Shown());
        library.Page.Rows.Fit(4);
        Assert.Equal(Ids(1, 32), Shown());
        library.Page.Rows.Fit(7);
        Assert.Equal(Ids(1, 35), Shown());

        library.NameFilter = "Game 0";
        Assert.Equal(Ids(1, 28), Shown());
    }

    [Fact]
    public async Task TurningDetailsOffMakesTheGamesPostersUntilTurnedOnAgain()
    {
        await Open(100);
        ReachEnd();
        List<string?> changed = [];
        library.PropertyChanged += (_, args) => changed.Add(args.PropertyName);
        Assert.True(library.IsDetailed);

        library.IsDetailed = false;

        Assert.Equal([nameof(library.IsDetailed)], changed);
        Assert.True(library.Recommendations.Page.IsDetailed);
        Assert.Equal(Ids(1, 24), Shown());
        Assert.All(library.Page.Cards, x => Assert.True(x.IsPoster));
        ReachEnd();
        Assert.Equal(Ids(1, 36), Shown());
        Assert.All(library.Page.Cards, x => Assert.True(x.IsPoster));

        // It is no filter, so neither clearing the filters nor changing them turns the details back on.
        library.ClearFilters();
        await library.Searching;
        Assert.False(library.IsDetailed);
        Assert.All(library.Page.Cards, x => Assert.True(x.IsPoster));

        library.IsDetailed = true;
        Assert.All(library.Page.Cards, x => Assert.False(x.IsPoster));
    }

    [Fact]
    public async Task ChangingTheListOrItsFiltersStartsWithTheFirstRows()
    {
        test.Wishlist.AddRange(Ids(101, 50));
        await Open(60);
        ReachEnd();

        library.Show(GameOwnership.Backburner);

        Assert.Equal(24, library.Page.Cards.Count);
        ReachEnd();
        library.NameFilter = "Game 1";
        Assert.Equal(24, library.Page.Cards.Count);
    }

    [Fact]
    public async Task LoadingMoreDoesNotShiftTheCardsAfterAGameIsTakenOffTheList()
    {
        test.Wishlist.AddRange(Ids(101, 30));
        await Open(0);
        library.Show(GameOwnership.Backburner);
        uint[] first = Shown();

        await library.Page.Cards[3].Entry.TrackCommand.ExecuteAsync(null);
        ReachEnd();

        Assert.Equal(30, library.Page.Cards.Count);
        Assert.Equal(first, Shown().Take(24));
    }

    [Fact]
    public async Task ARefreshKeepsTheRowsThatWereLoaded()
    {
        await Open(60);
        ReachEnd();
        ObservableCollection<IGameCard> cards = library.Page.Cards;
        IGameCard first = cards[0];

        test.Resumes(test.SignIn(Owned(55)));
        await library.RefreshCommand.ExecuteAsync(null);
        Assert.Same(cards, library.Page.Cards);
        Assert.Same(first, library.Page.Cards[0]);
        Assert.Equal(Ids(1, 36), Shown());

        test.Resumes(test.SignIn(Owned(30)));
        await library.RefreshCommand.ExecuteAsync(null);
        Assert.Equal(Ids(1, 30), Shown());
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
    public async Task AllGamesAreReadFromTheStoreAsTheEndIsReached()
    {
        // Enough games left out that one request cannot fill six rows.
        test.Wishlist.AddRange(Ids(1, 10));
        test.Defaults = new() { ExcludedOwnership = GameOwnership.Backburner };
        await Open(0);
        await library.Searching;

        Assert.Equal(Ids(11, 24), Shown());
        Assert.Equal(1, Searches());

        ReachEnd();
        Assert.Equal(Ids(11, 36), Shown());
        Assert.Equal(1, Searches());

        ReachEnd();
        await library.Searching;

        Assert.Equal(Ids(11, 48), Shown());
        Assert.Equal(2, Searches());
        library.ToggleRecommendationsCommand.Execute(null);
        ReachEnd();
        library.ShowCommand.Execute(GameList.All);
        Assert.Equal(Ids(11, 24), Shown());
        Assert.Equal(2, Searches());
    }

    [Fact]
    public async Task NothingFurtherIsAskedForWhileTheStoreIsBeingRead()
    {
        await Open(0);
        library.ClearFilters();
        await library.Searching;
        ReachEnd();
        ReachEnd();
        test.Store.Setup(x => x.Search(It.IsAny<StoreSearchQuery>(), It.IsAny<CancellationToken>()))
            .Returns(async (StoreSearchQuery _, CancellationToken cancellation) =>
            {
                await Task.Delay(Timeout.Infinite, cancellation);
                return new StoreSearchPage { AppIds = [], Total = 0 };
            });
        int searches = Searches();

        ReachEnd();
        ReachEnd();
        ReachEnd();

        Assert.NotNull(library.Status);
        Assert.Equal(searches + 1, Searches());
        Assert.Equal(60, library.Page.Rows.Count);
        Assert.Equal(Ids(1, 50), Shown());
    }

    [Fact]
    public async Task AFailureToReadFurtherKeepsTheCardsAndWaitsToBeRetried()
    {
        await Open(0);
        library.ClearFilters();
        await library.Searching;
        ReachEnd();
        ReachEnd();
        test.Store.SetupSequence(x => x.Search(It.IsAny<StoreSearchQuery>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new SteamStoreException("Busy."))
            .ReturnsAsync(new StoreSearchPage { AppIds = Ids(51, 50), Total = 200 });
        int searches = Searches();

        ReachEnd();
        await library.Searching;
        ReachEnd();

        Assert.Equal("Busy.", library.ErrorMessage);
        Assert.Equal(Ids(1, 50), Shown());
        Assert.Equal(searches + 1, Searches());
        Assert.True(library.CanRetry);

        library.RetryCommand.Execute(null);
        await library.Searching;

        Assert.Equal(Ids(1, 60), Shown());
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

    private void ReachEnd()
        => library.Page.Rows.ReachEnd();

    private int Searches()
        => test.Store.Invocations.Count(x => x.Method.Name == nameof(ISteamStore.Search));
}
