namespace Markwardt.SteamCurator.Tests;

public sealed class SortingTests
{
    private readonly TestLibrary test = new();
    private readonly LibraryViewModel library;
    private readonly List<StoreSearchQuery> queries = [];
    private readonly DateTimeOffset now = DateTimeOffset.UtcNow;

    public SortingTests()
    {
        test.Add(1, "Alpha", 70);
        test.Add(2, "Beta", 90);
        test.Add(3, "Gamma", 99, 5000);
        test.Add(4, "Delta", 95, 5000);
        test.Add(5, "Epsilon", 50);
        test.Sell(1, 0, 400);
        test.Sell(2, 9.99m, 0);
        test.Sell(3, 59.99m, 2000);
        test.Sell(4, null, -60, true);
        test.Sell(5, null, -30, true);
        test.Appraisals[1] = Appraisal.Like;
        test.Appraisals[2] = Appraisal.Favorite;
        test.Appraisals[3] = Appraisal.Hate;
        test.Wishlist.AddRange([1, 2, 3, 4, 5]);
        library = test.Create();
    }

    [Fact]
    public async Task SortingByAppraisalHeadsASectionForEachLevelAndOtherSortsHaveNone()
    {
        await OpenWishlist();
        Assert.All(library.Page.Cards, x => Assert.Null(x.Heading));

        Sort("Appraisal");

        Assert.Equal(["Beta", "Alpha", "Gamma", "Delta", "Epsilon"], library.Page.Cards.Select(x => x.Entry.Name));
        Assert.Equal(["Favorite", "Like", "Hate", "Unappraised", null], library.Page.Cards.Select(x => x.Heading?.Name));
        Assert.Equal([Appraisal.Favorite, Appraisal.Like, Appraisal.Hate, null, null], library.Page.Cards.Select(x => x.Heading?.Appraisal));
        Assert.Equal([true, true, true, false, false], library.Page.Cards.Select(x => x.Heading?.HasIcon ?? false));

        Sort("Rating");

        Assert.All(library.Page.Cards, x => Assert.Null(x.Heading));
    }

    [Fact]
    public async Task SortingByDiscountListsTheBiggestFirstAndGamesNotOnSaleLastByName()
    {
        test.Discount(2, 30);
        test.Discount(4, 75);
        await OpenWishlist();

        Sort("Discount");

        Assert.Equal(["Delta", "Beta", "Alpha", "Epsilon", "Gamma"], Names());
        Assert.Equal("Discount", library.Sort.Summary);
        Assert.All(library.Page.Cards, x => Assert.Null(x.Heading));
    }

    [Fact]
    public async Task SortingByDiscountIgnoresTheSaleOfAGameThatIsOwned()
    {
        test.Discount(2, 30);
        test.Discount(3, 90);
        test.Resumes(test.SignIn(new OwnedGame { AppId = 3, Name = "Gamma" }));
        await library.Open(test.Session);
        library.Show(GameOwnership.Backburner | GameOwnership.Owned);

        Sort("Discount");

        Assert.Equal(["Beta", "Alpha", "Delta", "Epsilon", "Gamma"], Names());
    }

    [Fact]
    public async Task SortingByPriceListsTheCheapestFirstAndGamesWithoutAPriceLastByName()
    {
        await OpenWishlist();

        Sort("Price");

        Assert.Equal(["Alpha", "Beta", "Gamma", "Delta", "Epsilon"], Names());
        Assert.Equal("Price", library.Sort.Summary);
        Assert.All(library.Page.Cards, x => Assert.Null(x.Heading));
    }

    [Fact]
    public async Task SortingByPriceListsAGameThatIsOwnedAmongThoseWithoutAPrice()
    {
        test.Resumes(test.SignIn(new OwnedGame { AppId = 2, Name = "Beta" }));
        await library.Open(test.Session);
        library.Show(GameOwnership.Backburner | GameOwnership.Owned);

        Sort("Price");

        Assert.Equal(["Alpha", "Gamma", "Beta", "Delta", "Epsilon"], Names());
    }

    [Fact]
    public async Task ASearchByPriceFromALowestOneStartsWhereSuchGamesBegin()
    {
        Shelve(2000, x => x / 100m);
        await Open();
        await library.Searching;
        Sort("Price");
        await library.Searching;
        queries.Clear();

        library.Price.Shortcuts.Single(x => x.Label == "Over $10").ToggleCommand.Execute(null);
        await library.Searching;

        // The games from $10 up begin a thousand in, and are reached in a handful of requests rather than page by page.
        Assert.InRange(queries.Count, 1, 12);
        Assert.InRange(queries[^1].Start, 900, 1000);
        Assert.Equal(1000u, library.Games[0].AppId);
    }

    [Fact]
    public async Task ASearchByPriceEndsAtThePageWhereEveryGameIsOverTheHighestPrice()
    {
        // Outside the US the store is not asked for a highest price, so it goes on to the dearer games.
        Shelve(2000, x => x < 5 ? 1 : 50);
        await Open();
        await library.Searching;
        Sort("Price");
        await library.Searching;
        queries.Clear();

        library.Price.Shortcuts.Single(x => x.Label == "Under $10").ToggleCommand.Execute(null);
        await library.Searching;

        Assert.Equal(2, queries.Count);
        Assert.Equal(5, library.Games.Count);
        Assert.False(library.CanRetry);
    }

    [Fact]
    public async Task SortingByTrackingHeadsASectionForEachLevel()
    {
        test.Tracked[3] = Tracking.Priority;
        test.Tracked[1] = Tracking.Tracked;
        test.Tracked[4] = Tracking.Priority;
        await Open();
        library.Show(GameOwnership.Priority | GameOwnership.Tracked | GameOwnership.Backburner);

        Sort("Tracking");

        Assert.Equal([Tracking.Priority, Tracking.Priority, Tracking.Tracked, Tracking.Backburner, Tracking.Backburner], library.Page.Cards.Select(x => x.Entry.Tracking));
        Assert.Equal(["Priority", null, "Tracked", "Backburner", null], library.Page.Cards.Select(x => x.Heading?.Name));
        Assert.Equal(Tracking.Priority, library.Page.Cards[0].Heading!.Tracking);
    }

    [Theory]
    [InlineData("Appraisal", "Beta,Alpha,Gamma,Delta,Epsilon")]
    [InlineData("Rating", "Gamma,Delta,Beta,Alpha,Epsilon")]
    [InlineData("Release Date", "Delta,Epsilon,Beta,Alpha,Gamma")]
    [InlineData("Alphabetical", "Alpha,Beta,Delta,Epsilon,Gamma")]
    public async Task ListsAreOrderedAsChosen(string sort, string expected)
    {
        await OpenWishlist();

        Sort(sort);

        Assert.Equal(expected.Split(','), Names());
        Assert.Equal(sort, library.Sort.Summary);
    }

    [Fact]
    public async Task SortingByTrackingListsThePrioritiesFirstThenTrackedThenTheBackburner()
    {
        test.Tracked[3] = Tracking.Priority;
        test.Tracked[1] = Tracking.Tracked;
        test.Tracked[4] = Tracking.Priority;
        await Open();
        library.Show(GameOwnership.Priority | GameOwnership.Tracked | GameOwnership.Backburner);

        Sort("Tracking");

        Assert.Equal(["Delta", "Gamma", "Alpha", "Beta", "Epsilon"], Names());
        Assert.Equal("Tracking", library.Sort.Summary);
    }

    [Fact]
    public async Task TheRandomOrderListsEveryGameInAnOrderThatStaysUntilItIsChosenAgain()
    {
        await OpenWishlist();

        Sort("Random");

        string[] ordered = [.. library.Games.OrderBy(x => HashCode.Combine(x.AppId, library.Sort.Seed)).Select(x => x.Name)];
        Assert.Equal(["Alpha", "Beta", "Delta", "Epsilon", "Gamma"], Names().Order());
        Assert.Equal(ordered, Names());
        Assert.Equal("Random", library.Sort.Summary);
        string[] before = [.. Names()];

        await library.Games.Single(x => x.Name == "Epsilon").AppraiseCommand.ExecuteAsync(Appraisal.Love);
        await library.Games.Single(x => x.Name == "Beta").AppraiseCommand.ExecuteAsync(Appraisal.Like);

        Assert.Equal(before, Names());
        Assert.Equal(Names(), library.Page.Cards.Select(x => x.Entry.Name));

        int seed = library.Sort.Seed;
        Sort("Random");
        Assert.Equal(GameSort.Default, library.Sort.Value);
        Sort("Random");

        Assert.NotEqual(seed, library.Sort.Seed);
        Assert.Equal([.. library.Games.OrderBy(x => HashCode.Combine(x.AppId, library.Sort.Seed)).Select(x => x.Name)], Names());
        Assert.True(library.Games.Count >= 3);
    }

    [Fact]
    public async Task AViewCanKeepTheRandomOrderAndShufflesAgainEachTimeItIsChosen()
    {
        test.Defaults = new() { IncludedOwnership = GameOwnership.Backburner };
        test.Views = test.Views with
        {
            Named =
            [
                new() { Name = "Shuffled", Filters = new() { IncludedOwnership = GameOwnership.Backburner, Sort = GameSort.Random } },
                new() { Name = "Rated", Filters = new() { IncludedOwnership = GameOwnership.Backburner, Sort = GameSort.Rating } }
            ]
        };
        await Open();

        library.Views.Choices.Single(x => x.Name == "Shuffled").ChooseCommand.Execute(null);

        Assert.Equal(GameSort.Random, library.Sort.Value);
        int seed = library.Sort.Seed;
        Assert.Equal([.. library.Games.OrderBy(x => HashCode.Combine(x.AppId, seed)).Select(x => x.Name)], Names());

        library.Views.Choices.Single(x => x.Name == "Rated").ChooseCommand.Execute(null);
        library.Views.Choices.Single(x => x.Name == "Shuffled").ChooseCommand.Execute(null);

        Assert.NotEqual(seed, library.Sort.Seed);
    }

    [Fact]
    public async Task AllGamesAreSearchedFromAPageOfTheStoreChosenByChanceAndShuffledWithinEachPage()
    {
        Find(220, 1, 2, 3, 4, 5);
        await Open();
        await library.Searching;
        queries.Clear();

        Sort("Random");
        await library.Searching;

        Assert.Equal(1, queries[0].Count);
        StoreSearchQuery[] pages = [.. queries.Skip(1)];
        Assert.NotEmpty(pages);
        Assert.All(pages, x => Assert.Equal(50, x.Count));
        Assert.All(pages, x => Assert.InRange(x.Start, 0, 219));
        Assert.All(pages, x => Assert.Equal(0, x.Start % 50));
        Assert.All(queries, x => Assert.Equal(StoreSearchOrder.Rating, x.Order));
        Dictionary<uint, string> names = new() { [1] = "Alpha", [2] = "Beta", [3] = "Gamma", [4] = "Delta", [5] = "Epsilon" };
        string[] expected = [.. new uint[] { 1, 2, 3, 4, 5 }.OrderBy(x => HashCode.Combine(x, library.Sort.Seed)).Select(x => names[x])];
        Assert.Equal(expected, Names().Take(5));
    }

    [Fact]
    public async Task ARandomOrderIsOnlyShuffledWhereTheStoreListsNewestFirst()
    {
        Find(220, 1, 2, 3);
        await Open();
        await library.Searching;
        library.Release.Shortcuts.Single(x => x.Label == "This Month").ToggleCommand.Execute(null);
        await library.Searching;
        queries.Clear();

        Sort("Random");
        await library.Searching;

        Assert.Equal(StoreSearchOrder.Newest, queries[0].Order);
        Assert.NotEqual(1, queries[0].Count);
        Assert.Equal(0, queries[0].Start);
    }

    [Fact]
    public async Task SortingByTrackingListsTheTrackedGamesAndThenTheStores()
    {
        test.Wishlist.Clear();
        test.Tracked[2] = Tracking.Tracked;
        test.Tracked[5] = Tracking.Priority;
        Find(3, 4, 2, 1);
        await Open();

        Sort("Tracking");
        await library.Searching;

        Assert.Equal(["Epsilon", "Beta", "Delta", "Alpha"], Names());
    }

    [Fact]
    public async Task AppraisingAGameMovesItToItsPlaceInTheAppraisalOrder()
    {
        await OpenWishlist();
        Sort("Appraisal");
        Assert.Equal(["Beta", "Alpha", "Gamma", "Delta", "Epsilon"], Names());

        await library.Games.Single(x => x.Name == "Epsilon").AppraiseCommand.ExecuteAsync(Appraisal.Love);
        Assert.Equal(["Beta", "Epsilon", "Alpha", "Gamma", "Delta"], Names());
        Assert.Equal(Names(), library.Page.Cards.Select(x => x.Entry.Name));

        await library.Games.Single(x => x.Name == "Beta").AppraiseCommand.ExecuteAsync(null);
        Assert.Equal(["Epsilon", "Alpha", "Gamma", "Beta", "Delta"], Names());
        Assert.Equal(Names(), library.Page.Cards.Select(x => x.Entry.Name));
    }

    [Fact]
    public async Task TrackingAGameMovesItToItsPlaceInTheTrackingOrder()
    {
        await Open();
        library.Show(GameOwnership.Priority | GameOwnership.Tracked | GameOwnership.Backburner);
        Sort("Tracking");
        Assert.Equal(["Alpha", "Beta", "Delta", "Epsilon", "Gamma"], Names());

        await library.Games.Single(x => x.Name == "Gamma").TrackCommand.ExecuteAsync(Tracking.Priority);
        Assert.Equal(["Gamma", "Alpha", "Beta", "Delta", "Epsilon"], Names());

        await library.Games.Single(x => x.Name == "Delta").TrackCommand.ExecuteAsync(Tracking.Tracked);
        Assert.Equal(["Gamma", "Delta", "Alpha", "Beta", "Epsilon"], Names());
        Assert.Equal(Names(), library.Page.Cards.Select(x => x.Entry.Name));
    }

    [Fact]
    public async Task ChangesThatDoNotAffectTheOrderLeaveTheListAlone()
    {
        await OpenWishlist();
        Sort("Alphabetical");
        string[] before = Names().ToArray();

        await library.Games.Single(x => x.Name == "Gamma").AppraiseCommand.ExecuteAsync(Appraisal.Love);
        await library.Games.Single(x => x.Name == "Alpha").TrackCommand.ExecuteAsync(Tracking.Priority);

        Assert.Equal(before, Names());
    }

    [Fact]
    public async Task PressingTheChosenSortAgainGoesBackToTheOrderTheFiltersDecide()
    {
        await OpenWishlist();
        string[] before = Names().ToArray();
        Sort("Alphabetical");

        Sort("Alphabetical");

        Assert.Equal(GameSort.Default, library.Sort.Value);
        Assert.Equal(before, Names());
        Assert.Empty(library.Sort.Summary);
    }

    [Fact]
    public async Task UpcomingGamesSortedByReleaseDateListTheSoonestFirst()
    {
        await OpenWishlist();
        Sort("Release Date");

        library.Release.Shortcuts.Single(x => x.Label == "Upcoming").ToggleCommand.Execute(null);

        Assert.Equal(["Epsilon", "Delta"], Names());
    }

    [Fact]
    public async Task SortingByLastPlayedListsThePlayedGamesAndThenTheStores()
    {
        Find(3, 2, 3, 4);
        test.Resumes(test.SignIn(
            new OwnedGame { AppId = 1, Name = "Alpha", LastPlayed = now.AddDays(-9) },
            new OwnedGame { AppId = 2, Name = "Beta" },
            new OwnedGame { AppId = 3, Name = "Gamma", LastPlayed = now.AddDays(-1) }));
        await library.Open(test.Session);
        await library.Searching;

        Sort("Last Played");
        await library.Searching;

        // Gamma is among the store's matches too, but is listed once.
        Assert.Equal(["Gamma", "Alpha", "Beta", "Delta"], Names());

        Sort("Last Played");
        await library.Searching;

        Assert.Equal(["Beta", "Gamma", "Delta"], Names());
    }

    [Fact]
    public async Task SortingByPlaytimeListsTheMostPlayedGamesFirstAndThenTheStores()
    {
        Find(3, 2, 3, 4);
        test.Resumes(test.SignIn(
            new OwnedGame { AppId = 1, Name = "Alpha", Playtime = TimeSpan.FromHours(2) },
            new OwnedGame { AppId = 2, Name = "Beta" },
            new OwnedGame { AppId = 3, Name = "Gamma", Playtime = TimeSpan.FromHours(30) }));
        await library.Open(test.Session);
        await library.Searching;

        Sort("Playtime");
        await library.Searching;

        Assert.Equal(["Gamma", "Alpha", "Beta", "Delta"], Names());
    }

    [Fact]
    public async Task SortingByPlaytimePutsUnplayedAndUnownedGamesLast()
    {
        test.Resumes(test.SignIn(
            new OwnedGame { AppId = 1, Name = "Alpha", Playtime = TimeSpan.FromMinutes(5) },
            new OwnedGame { AppId = 3, Name = "Gamma", Playtime = TimeSpan.FromHours(9) }));
        await library.Open(test.Session);
        library.Show(GameOwnership.Backburner);

        Sort("Playtime");

        Assert.Equal(["Gamma", "Alpha", "Beta", "Delta", "Epsilon"], Names());
    }

    [Fact]
    public async Task SortingByLastPlayedPutsNeverPlayedWishlistedGamesLast()
    {
        test.Resumes(test.SignIn(new OwnedGame { AppId = 3, Name = "Gamma", LastPlayed = now }));
        await library.Open(test.Session);
        library.Show(GameOwnership.Backburner);

        Sort("Last Played");

        Assert.Equal(["Gamma", "Alpha", "Beta", "Delta", "Epsilon"], Names());
    }

    [Fact]
    public async Task SortingByAppraisalListsTheAppraisedGamesAndThenTheStores()
    {
        Find(3, 4, 2, 5);
        await Open();

        Sort("Appraisal");
        await library.Searching;

        Assert.Equal(["Beta", "Alpha", "Gamma", "Delta", "Epsilon"], Names());
        Assert.Equal(StoreSearchOrder.Rating, queries[^1].Order);
    }

    [Fact]
    public async Task TheLeadingGamesPassTheFiltersTooAndShowBeforeTheStoreAnswers()
    {
        TaskCompletionSource<StoreSearchPage> answer = new();
        test.Store.Setup(x => x.Search(It.IsAny<StoreSearchQuery>(), It.IsAny<CancellationToken>())).Returns(answer.Task);
        await Open();
        Sort("Appraisal");

        Assert.Equal(["Beta", "Alpha", "Gamma"], Names());
        library.NameFilter = "a";
        library.Rating.Shortcuts.Single(x => x.Label == "80%+").ToggleCommand.Execute(null);
        Assert.Equal(["Beta", "Gamma"], Names());

        answer.SetResult(new() { AppIds = [4], Total = 1 });
        await library.Searching;

        Assert.Equal(["Beta", "Gamma", "Delta"], Names());
    }

    [Fact]
    public async Task TheLeadingGamesStayWhenTheStoreCannotBeSearched()
    {
        test.Store.Setup(x => x.Search(It.IsAny<StoreSearchQuery>(), It.IsAny<CancellationToken>())).ThrowsAsync(new SteamStoreException("Busy."));
        await Open();

        Sort("Appraisal");
        await library.Searching;

        Assert.Equal(["Beta", "Alpha", "Gamma"], Names());
        Assert.Equal("Busy.", library.ErrorMessage);
        Assert.True(library.CanRetry);
    }

    [Fact]
    public async Task AGameAppraisedAmongTheStoresMovesUpWithTheAppraisedAndStaysThroughARefresh()
    {
        Find(2, 4, 5);
        await Open();
        Sort("Appraisal");
        await library.Searching;
        Assert.Equal(["Beta", "Alpha", "Gamma", "Delta", "Epsilon"], Names());

        await library.Games.Single(x => x.Name == "Epsilon").AppraiseCommand.ExecuteAsync(Appraisal.Love);
        Assert.Equal(["Beta", "Epsilon", "Alpha", "Gamma", "Delta"], Names());

        await library.RefreshCommand.ExecuteAsync(null);
        await library.Searching;

        Assert.Equal(["Beta", "Epsilon", "Alpha", "Gamma", "Delta"], Names());

        Sort("Appraisal");
        Sort("Appraisal");
        await library.Searching;

        Assert.Equal(["Beta", "Epsilon", "Alpha", "Gamma", "Delta"], Names());
    }

    [Fact]
    public async Task TheStoreIsReadOnlyOnceTheLeadingGamesNoLongerFillTheRows()
    {
        uint[] mine = Enumerable.Range(101, 30).Select(x => (uint)x).ToArray();
        foreach (uint appId in mine)
        {
            test.Add(appId, $"Mine {appId}");
            test.Appraisals[appId] = Appraisal.Favorite;
        }

        Find(500, 4, 5);
        await Open();
        queries.Clear();

        Sort("Appraisal");
        await library.Searching;

        // One reading, which tells how many matches the store has.
        Assert.Single(queries);
        Assert.Equal(24, library.Page.Cards.Count);
        library.Page.Rows.ReachEnd();
        Assert.True(library.Page.Cards.Count > 24);
    }

    [Theory]
    [InlineData("Rating", "Rating")]
    [InlineData("Release Date", "Newest")]
    [InlineData("Alphabetical", "Name")]
    [InlineData("Price", "Price")]
    public async Task AllGamesAreSearchedInTheChosenOrder(string sort, string order)
    {
        Find(2, 1, 2);
        await Open();
        await library.Searching;

        Sort(sort);
        await library.Searching;

        Assert.Equal(Enum.Parse<StoreSearchOrder>(order), queries[^1].Order);
        Assert.False(queries[^1].IsUpcomingOnly);
        Assert.Equal(["Alpha", "Beta"], Names());
    }

    [Theory]
    [InlineData("Rating", "Upcoming")]
    [InlineData("Release Date", "Upcoming")]
    [InlineData("Alphabetical", "Name")]
    [InlineData("Price", "Price")]
    public async Task OnlyUpcomingGamesAreSearchedForWhateverTheOrder(string sort, string order)
    {
        Find(2, 4, 5);
        await Open();
        Sort(sort);

        library.Release.Shortcuts.Single(x => x.Label == "Upcoming").ToggleCommand.Execute(null);
        await library.Searching;

        Assert.Equal(Enum.Parse<StoreSearchOrder>(order), queries[^1].Order);
        Assert.True(queries[^1].IsUpcomingOnly);
    }

    [Fact]
    public async Task AChosenOrderOutweighsWhatARecentReleaseWindowAsksFor()
    {
        Find(1, 2);
        await Open();
        Sort("Rating");

        library.Release.Shortcuts.Single(x => x.Label == "This Week").ToggleCommand.Execute(null);
        await library.Searching;

        Assert.Equal(StoreSearchOrder.Rating, queries[^1].Order);
    }

    [Fact]
    public async Task GamesTheStoreGivesNoNameAreLeftOutOfAnAlphabeticalSearch()
    {
        Find(3, 77, 1, 2);
        await Open();
        await library.Searching;
        Assert.Equal(["App 77", "Alpha", "Beta"], Names());

        Sort("Alphabetical");
        await library.Searching;

        Assert.Equal(["Alpha", "Beta"], Names());
    }

    [Fact]
    public async Task TheOrderIsNotCountedAsAFilter()
    {
        await OpenWishlist();
        Sort("Alphabetical");
        Assert.Equal(1, library.ChosenFilterCount);
    }

    [Fact]
    public async Task ViewsKeepTheOrder()
    {
        test.Defaults = new() { IncludedOwnership = GameOwnership.Backburner, Sort = GameSort.Alphabetical };
        test.Views = test.Views with { Named = [new() { Name = "Rated", Filters = new() { IncludedOwnership = GameOwnership.Backburner, Sort = GameSort.Rating } }] };
        List<SavedViews> saves = [];
        test.ViewStore.Setup(x => x.Save("user", It.IsAny<SavedViews>(), It.IsAny<CancellationToken>()))
            .Callback((string _, SavedViews views, CancellationToken _) => saves.Add(views))
            .Returns(Task.CompletedTask);

        await Open();
        Assert.Equal(["Alpha", "Beta", "Delta", "Epsilon", "Gamma"], Names());
        Assert.False(library.Views.IsChanged);

        library.Views.Choices.Single(x => x.Name == "Rated").ChooseCommand.Execute(null);
        Assert.Equal(["Gamma", "Delta", "Beta", "Alpha", "Epsilon"], Names());

        Sort("Appraisal");
        Assert.True(library.Views.IsChanged);

        library.Views.SaveCommand.Execute(null);
        await library.Views.Prompt!.ConfirmCommand.ExecuteAsync(null);

        Assert.Equal(GameSort.Appraisal, Assert.Single(saves).Named.Single().Filters.Sort);
        Assert.False(library.Views.IsChanged);
    }

    [Fact]
    public async Task TheOrderOutlivesAVisitToTheRecommendationsAndIsForgottenOnClosing()
    {
        await Open();
        Sort("Alphabetical");

        library.ShowCommand.Execute(GameList.Recommended);
        library.ShowCommand.Execute(GameList.All);
        Assert.Equal(GameSort.Alphabetical, library.Sort.Value);

        library.Close();

        Assert.Equal(GameSort.Default, library.Sort.Value);
    }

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

    private void Sort(string label)
        => library.Sort.Choices.Single(x => x.Label == label).ToggleCommand.Execute(null);

    private void Find(int total, params uint[] appIds)
        => test.Store
            .Setup(x => x.Search(It.IsAny<StoreSearchQuery>(), It.IsAny<CancellationToken>()))
            .Callback((StoreSearchQuery query, CancellationToken _) => queries.Add(query))
            .ReturnsAsync(new StoreSearchPage { AppIds = appIds, Total = total });

    // A store of games listed in the order their ids are in, each at the price its id gives.
    private void Shelve(int total, Func<uint, decimal> price)
    {
        test.Store
            .Setup(x => x.Search(It.IsAny<StoreSearchQuery>(), It.IsAny<CancellationToken>()))
            .Callback((StoreSearchQuery query, CancellationToken _) => queries.Add(query))
            .ReturnsAsync((StoreSearchQuery query, CancellationToken _) => new StoreSearchPage
            {
                AppIds = Enumerable.Range(query.Start, Math.Max(0, Math.Min(Math.Max(query.Count, 25), total - query.Start))).Select(x => (uint)x).ToList(),
                Total = total
            });
        test.Store
            .Setup(x => x.GetGames(It.IsAny<IReadOnlyCollection<uint>>(), It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((IReadOnlyCollection<uint> ids, string _, CancellationToken _) => ids.Select(x => new StoreGame { AppId = x, Name = $"Game {x:0000}", Price = price(x) }).ToList());
    }

    private IEnumerable<string> Names()
        => library.Games.Select(x => x.Name);
}
