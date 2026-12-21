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
        Assert.Equal(2, library.ChosenFilterCount);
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
        Assert.Equal(3, library.ChosenFilterCount);

        library.ClearFilters();
        Assert.Equal(0, library.ChosenFilterCount);
        library.Show(GameOwnership.Backburner);
        Assert.Equal(4, library.Games.Count);

        Press(library.Release, "This Week");
        Assert.Equal(["Beta"], Names());
        Press(library.Release, "Upcoming");
        Assert.Equal(["Delta"], Names());

        library.Release.From = DateTime.Today.AddDays(-500);
        Assert.Equal(["Beta", "Alpha"], Names());
        library.Release.To = DateTime.Today.AddDays(-100);
        Assert.Equal(["Alpha"], Names());
    }

    [Fact]
    public async Task ListsAreFilteredByTheDiscountAndAGameNotOnSaleIsNoneOff()
    {
        test.Discount(2, 50);
        test.Discount(3, 85);
        await OpenWishlist();
        Assert.Equal(["20%+", "40%+", "60%+", "80%+"], library.Discount.Shortcuts.Select(x => x.Label));

        Press(library.Discount, "40%+");
        Assert.Equal(["Gamma", "Beta"], Names());
        Assert.Equal(2, library.ChosenFilterCount);
        Assert.Equal("40% And Up", library.Discount.Summary);

        Press(library.Discount, "80%+");
        Assert.Equal(["Gamma"], Names());

        library.Discount.MinimumText = string.Empty;
        library.Discount.MaximumText = "0";
        Assert.Equal(["Delta", "Alpha"], Names());

        library.Discount.MaximumText = "120";
        Assert.True(library.Discount.IsMaximumInvalid);

        library.ClearFilters();
        Assert.Equal(0, library.ChosenFilterCount);
        library.Show(GameOwnership.Backburner);
        Assert.Equal(4, library.Games.Count);
    }

    [Fact]
    public async Task ListsAreFilteredByTheNumberOfReviews()
    {
        await OpenWishlist();

        Press(library.ReviewCount, "1k+");
        Assert.Equal(["Gamma", "Delta"], Names());
        Assert.Equal(2, library.ChosenFilterCount);

        library.ReviewCount.MaximumText = "4k";
        Assert.Empty(Names());

        library.ReviewCount.MaximumText = string.Empty;
        Press(library.ReviewCount, "1k+");
        Press(library.ReviewCount, "10+");
        Assert.Equal(["Gamma", "Delta", "Beta", "Alpha"], Names());

        Press(library.Rating, "90%+");
        Assert.Equal(3, library.ChosenFilterCount);
        Assert.Equal(["Gamma", "Delta", "Beta"], Names());

        library.ClearFilters();
        Assert.Equal(0, library.ChosenFilterCount);
        Assert.False(library.ReviewCount.IsActive);
        Assert.Equal(string.Empty, library.ReviewCount.MinimumText);
    }

    [Fact]
    public async Task AllGamesLeaveOutTheReviewCountHereToo()
    {
        Find(4, 1, 2, 3, 4);
        await Open();
        queries.Clear();

        Press(library.ReviewCount, "1k+");
        await library.Searching;

        Assert.Equal(["Gamma", "Delta"], Names());
        Assert.Equal(100, Assert.Single(queries).Count);
    }

    [Fact]
    public async Task AppraisingAGameKeepsItsRowUntilTheListIsRebuilt()
    {
        await OpenWishlist();
        Press(library.Appraisals, "Favorite");

        await library.Games[0].AppraiseCommand.ExecuteAsync(Appraisal.Hate);
        await library.RefreshCommand.ExecuteAsync(null);
        Assert.Equal(["Beta"], Names());

        library.ToggleRecommendationsCommand.Execute(null);
        library.ShowCommand.Execute(GameList.All);
        Assert.Empty(library.Games);
    }

    [Fact]
    public async Task AllGamesFilteredByAppraisalAreListedWithoutSearching()
    {
        test.Ignored.Add(3);
        await OpenWishlist();

        library.Appraisals.MaximumIndex = (int)Appraisal.Favorite;
        test.Store.Invocations.Clear();
        library.Show(GameOwnership.None);

        Assert.Equal(["Gamma", "Beta", "Alpha"], Names());
        Press(library.Price, "Under $10");
        Press(library.Rating, "80%+");
        Assert.Equal(["Beta"], Names());
        test.Store.Verify(x => x.Search(It.IsAny<StoreSearchQuery>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task TheStoreIsSearchedAgainOnceTheAppraisalFilterIsGone()
    {
        Find(2, 3, 4);
        await Open();
        await library.Searching;
        Assert.Equal(["Gamma", "Delta"], Names());

        Press(library.Appraisals, "Like");
        Assert.Equal(["Alpha"], Names());
        library.Page.Rows.ReachEnd();
        Assert.Null(library.Status);
        Assert.Equal(["Alpha"], Names());

        Press(library.Appraisals, "Like");
        await library.Searching;

        Assert.Equal(["Gamma", "Delta"], Names());
        Assert.Equal(2, queries.Count);
    }

    [Fact]
    public async Task AllGamesLeaveOutHereWhatTheStoreCannotAndAskForLargerPages()
    {
        Find(4, 1, 2, 3, 4);
        await Open();
        Press(library.Rating, "80%+");
        queries.Clear();

        Press(library.Price, "Under $20");
        await library.Searching;

        Assert.Equal(["Beta"], Names());
        StoreSearchQuery query = Assert.Single(queries);
        Assert.Equal(100, query.Count);
        Assert.Equal(20, query.MaximumPrice);
        Assert.Equal(StoreSearchOrder.Rating, query.Order);
    }

    [Fact]
    public async Task HowManyOfAllGamesPassIsOnlyKnownOnceAllAreRead()
    {
        Find(5000, 3);
        await Open();
        queries.Clear();

        Press(library.Price, "Over $40");
        await library.Searching;

        Assert.Equal("Search further (1,000 of 5,000 searched)", library.RetryText);
        Assert.Equal(Enumerable.Range(0, 10).Select(x => x * 100), queries.Select(x => x.Start));

        // Reaching the end does not go on by itself where the reading gave up.
        library.Page.Rows.ReachEnd();
        Assert.Equal(10, queries.Count);
    }

    [Fact]
    public async Task ARecentReleaseWindowIsSearchedNewestFirstAndOnlyAsFarAsItReaches()
    {
        test.Store
            .Setup(x => x.Search(It.IsAny<StoreSearchQuery>(), It.IsAny<CancellationToken>()))
            .Callback((StoreSearchQuery query, CancellationToken _) => queries.Add(query))
            .ReturnsAsync((StoreSearchQuery query, CancellationToken _) =>
                new StoreSearchPage { AppIds = query.Start == 0 ? [2] : [1, 3], Total = 5000 });
        await Open();
        queries.Clear();

        Press(library.Release, "This Week");
        await library.Searching;

        Assert.Equal(["Beta"], Names());
        Assert.Equal([StoreSearchOrder.Newest, StoreSearchOrder.Newest], queries.Select(x => x.Order));
        Assert.False(library.CanRetry);
    }

    [Fact]
    public async Task UpcomingGamesAreSearchedSoonestFirst()
    {
        Find(2, 4, 2);
        await Open();
        await library.Searching;

        Press(library.Release, "Upcoming");
        await library.Searching;

        Assert.Equal(["Delta"], Names());
        Assert.Equal(StoreSearchOrder.Upcoming, queries[^1].Order);
    }

    private void Find(int total, params uint[] appIds)
        => test.Store
            .Setup(x => x.Search(It.IsAny<StoreSearchQuery>(), It.IsAny<CancellationToken>()))
            .Callback((StoreSearchQuery query, CancellationToken _) => queries.Add(query))
            .ReturnsAsync(new StoreSearchPage { AppIds = appIds, Total = total });

    private Task Open()
    {
        test.Resumes(test.SignIn());
        return library.Open(test.Session);
    }

    private async Task OpenWishlist()
    {
        await Open();
        library.Show(GameOwnership.Backburner);
    }

    private void Press<TValue>(IChoiceFilter<TValue> filter, string label)
        => filter.Shortcuts.Single(x => x.Label == label).ToggleCommand.Execute(null);

    private IEnumerable<string> Names()
        => library.Games.Select(x => x.Name);
}
