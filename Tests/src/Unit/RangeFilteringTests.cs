namespace Markwardt.SteamCurator.Tests;

public sealed class RangeFilteringTests
{
    private readonly TestLibrary test = new();
    private readonly LibraryViewModel library;
    private readonly List<StoreSearchQuery> queries = [];

    public RangeFilteringTests()
    {
        test.Add(1, "Alpha", 70);
        test.Add(2, "Beta", 90);
        test.Add(3, "Gamma", 99, 5000);
        test.Add(4, "Delta", 95, 5000);
        test.Sell(1, 0, 400);
        test.Sell(2, 9.99m, 0);
        test.Sell(3, 59.99m, 2000);
        test.Sell(4, null, null, true);
        test.Appraisals[1] = Appraisal.Like;
        test.Appraisals[2] = Appraisal.Favorite;
        test.Appraisals[3] = Appraisal.Hate;
        test.Wishlist.AddRange([1, 2, 3, 4]);
        library = test.Create();
    }

    [Fact]
    public async Task ListsAreFilteredByAppraisal()
    {
        await OpenWishlist();

        Press(library.Appraisals, "Favorite");
        Assert.Equal(["Beta"], Names());

        library.Appraisals.MinimumIndex = (int)Appraisal.Like;
        library.Appraisals.MaximumIndex = 0;

        Assert.Equal(["Beta", "Alpha"], Names());
        Assert.Equal("2 of 4 games", library.Summary);
        Assert.Equal(1, library.ChosenFilterCount);
    }

    [Fact]
    public async Task ListsAreFilteredByRatingReleaseDateAndPrice()
    {
        await OpenWishlist();

        Press(library.Rating, "90%+");
        Assert.Equal(["Gamma", "Delta", "Beta"], Names());

        Press(library.Price, "Under $10");
        Assert.Equal(["Beta"], Names());
        Press(library.Price, "Under $10");
        Press(library.Price, "Over $40");
        Assert.Equal(["Gamma"], Names());
        Assert.Equal(2, library.ChosenFilterCount);

        library.ClearFiltersCommand.Execute(null);
        Assert.Equal(4, library.Games.Count);
        Assert.Equal(0, library.ChosenFilterCount);

        Press(library.Release, "This week");
        Assert.Equal(["Beta"], Names());
        Press(library.Release, "Upcoming");
        Assert.Equal(["Delta"], Names());

        library.Release.From = DateTime.Today.AddDays(-500);
        Assert.Equal(["Beta", "Alpha"], Names());
        library.Release.To = DateTime.Today.AddDays(-100);
        Assert.Equal(["Alpha"], Names());
    }

    [Fact]
    public async Task AppraisingAGameKeepsItsRowUntilTheListIsRebuilt()
    {
        await OpenWishlist();
        Press(library.Appraisals, "Favorite");

        await library.Games[0].AppraiseCommand.ExecuteAsync(Appraisal.Hate);
        await library.RefreshCommand.ExecuteAsync(null);
        Assert.Equal(["Beta"], Names());

        library.ShowCommand.Execute(GameList.Owned);
        library.ShowCommand.Execute(GameList.Wishlist);
        Assert.Empty(library.Games);
    }

    [Fact]
    public async Task AllGamesFilteredByAppraisalAreListedWithoutSearching()
    {
        test.Ignored.Add(3);
        await OpenWishlist();

        library.Appraisals.MaximumIndex = (int)Appraisal.Favorite;
        library.ShowCommand.Execute(GameList.All);

        Assert.Equal(["Beta", "Alpha"], Names());
        Assert.Equal("2 games", library.Summary);
        Assert.Equal("All games, highest rated first", library.Title);
        Press(library.Price, "Under $10");
        Press(library.Rating, "80%+");
        Assert.Equal(["Beta"], Names());
        test.Store.Verify(x => x.Search(It.IsAny<StoreSearchQuery>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task TheStoreIsSearchedAgainOnceTheAppraisalFilterIsGone()
    {
        Find(2, 3, 4);
        await OpenWishlist();
        library.ShowCommand.Execute(GameList.All);
        await library.Searching;
        Assert.Equal(["Gamma", "Delta"], Names());

        Press(library.Appraisals, "Like");
        Assert.Equal(["Alpha"], Names());
        Assert.Null(library.Status);
        Assert.False(library.Pager.NextCommand.CanExecute(null));

        Press(library.Appraisals, "Like");
        await library.Searching;

        Assert.Equal(["Gamma", "Delta"], Names());
        Assert.Equal(2, queries.Count);
    }

    [Fact]
    public async Task AllGamesLeaveOutHereWhatTheStoreCannotAndAskForLargerPages()
    {
        Find(4, 1, 2, 3, 4);
        await OpenWishlist();
        Press(library.Rating, "80%+");
        Press(library.Price, "Under $20");

        library.ShowCommand.Execute(GameList.All);
        await library.Searching;

        Assert.Equal(["Beta"], Names());
        Assert.Equal("1 game", library.Summary);
        StoreSearchQuery query = Assert.Single(queries);
        Assert.Equal(100, query.Count);
        Assert.Equal(20, query.MaximumPrice);
        Assert.Equal(StoreSearchOrder.Rating, query.Order);
    }

    [Fact]
    public async Task HowManyOfAllGamesPassIsOnlyKnownOnceAllAreRead()
    {
        Find(5000, 3);
        await OpenWishlist();
        Press(library.Price, "Over $40");

        library.ShowCommand.Execute(GameList.All);
        await library.Searching;

        Assert.Equal("1 found so far", library.Summary);
        Assert.Equal("Search further (1,000 of 5,000 searched)", library.RetryText);
        Assert.Equal(Enumerable.Range(0, 10).Select(x => x * 100), queries.Select(x => x.Start));
        Assert.False(library.Pager.NextCommand.CanExecute(null));
    }

    [Fact]
    public async Task ARecentReleaseWindowIsSearchedNewestFirstAndOnlyAsFarAsItReaches()
    {
        test.Store
            .Setup(x => x.Search(It.IsAny<StoreSearchQuery>(), It.IsAny<CancellationToken>()))
            .Callback((StoreSearchQuery query, CancellationToken _) => queries.Add(query))
            .ReturnsAsync((StoreSearchQuery query, CancellationToken _) =>
                new StoreSearchPage { AppIds = query.Start == 0 ? [2] : [1, 3], Total = 5000 });
        await OpenWishlist();
        Press(library.Release, "This week");

        library.ShowCommand.Execute(GameList.All);
        await library.Searching;

        Assert.Equal("All games, newest first", library.Title);
        Assert.Equal(["Beta"], Names());
        Assert.Equal([StoreSearchOrder.Newest, StoreSearchOrder.Newest], queries.Select(x => x.Order));
        Assert.Equal("1 game", library.Summary);
        Assert.False(library.CanRetry);
    }

    [Fact]
    public async Task UpcomingGamesAreSearchedSoonestFirst()
    {
        Find(2, 4, 2);
        await OpenWishlist();
        library.ShowCommand.Execute(GameList.All);
        await library.Searching;

        Press(library.Release, "Upcoming");
        await library.Searching;

        Assert.Equal("All games, soonest first", library.Title);
        Assert.Equal(["Delta"], Names());
        Assert.Equal(StoreSearchOrder.Upcoming, queries[^1].Order);
    }

    private void Find(int total, params uint[] appIds)
        => test.Store
            .Setup(x => x.Search(It.IsAny<StoreSearchQuery>(), It.IsAny<CancellationToken>()))
            .Callback((StoreSearchQuery query, CancellationToken _) => queries.Add(query))
            .ReturnsAsync(new StoreSearchPage { AppIds = appIds, Total = total });

    private async Task OpenWishlist()
    {
        test.Resumes(test.SignIn());
        await library.Open(test.Session);
        library.ShowCommand.Execute(GameList.Wishlist);
    }

    private void Press<TValue>(IChoiceFilter<TValue> filter, string label)
        => filter.Shortcuts.Single(x => x.Label == label).ToggleCommand.Execute(null);

    private IEnumerable<string> Names()
        => library.Games.Select(x => x.Name);
}
