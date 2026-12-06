namespace Markwardt.SteamCurator.Tests;

public sealed class OwnershipFilteringTests
{
    private readonly TestLibrary test = new();
    private readonly LibraryViewModel library;
    private readonly List<StoreSearchQuery> queries = [];

    public OwnershipFilteringTests()
    {
        test.Add(1, "Mine", 60);
        test.Add(2, "Borrowed", 70);
        test.Add(3, "Wanted", 90);
        test.Add(4, "Borrowed and wanted", 80);
        test.Add(5, "Stranger", 95);
        test.Add(6, "Dismissed", 85);
        test.Wishlist.AddRange([3, 4]);
        test.Ignored.Add(6);
        library = test.Create();
    }

    [Fact]
    public async Task OpensOnTheStoreWithTheIgnoredGames()
    {
        Find(6, 1, 2, 3, 4, 5, 6);

        await Open();

        Assert.Equal(GameList.All, library.List);
        Assert.False(library.IsRecommendedList);
        Assert.Equal(["Mine", "Borrowed", "Wanted", "Borrowed and wanted", "Stranger", "Dismissed"], Names());
        Assert.Equal("CA", Assert.Single(queries).Country);
    }

    [Fact]
    public async Task TheStoreIsNotSearchedUntilTheCountryIsKnown()
    {
        Find(1, 5);
        TaskCompletionSource<SteamSignIn> steam = test.ResumesSlowly();

        Task opening = library.Open(test.Session);
        library.NameFilter = "Str";
        await library.Searching;
        Assert.Empty(queries);

        steam.SetResult(SignIn());
        await opening;
        await library.Searching;

        StoreSearchQuery query = Assert.Single(queries);
        Assert.Equal("CA", query.Country);
        Assert.Equal("Str", query.Term);
        Assert.Equal(["Stranger"], Names());
    }

    [Fact]
    public async Task WhatWasSavedSaysTheCountryBeforeSteamAnswers()
    {
        Find(1, 5);
        test.Cache.Setup(x => x.Load("user", It.IsAny<CancellationToken>()))
            .ReturnsAsync(new LibrarySnapshot { Account = "user", Country = "NZ", Games = [] });
        TaskCompletionSource<SteamSignIn> steam = test.ResumesSlowly();

        Task opening = library.Open(test.Session);
        await library.Searching;

        Assert.Equal("NZ", Assert.Single(queries).Country);
        Assert.Equal(["Stranger"], Names());
        steam.SetResult(SignIn());
        await opening;
    }

    [Fact]
    public async Task TheStoreIsStillSearchedWhenSteamCannotBeReached()
    {
        Find(1, 5);
        test.Library.Setup(x => x.Resume(test.Session, It.IsAny<IProgress<string>>(), It.IsAny<Action<SteamSignIn>>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new SteamLibraryException("Offline."));

        await library.Open(test.Session);
        await library.Searching;

        Assert.Equal(["Stranger"], Names());
        Assert.Equal("Offline.", library.ErrorMessage);
    }

    [Fact]
    public async Task ARefreshSearchesTheStoreAgainAfterAFailedFirstSearch()
    {
        test.Store.Setup(x => x.Search(It.IsAny<StoreSearchQuery>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new SteamStoreException("Busy."));
        await Open();
        Find(1, 5);

        await library.RefreshCommand.ExecuteAsync(null);
        await library.Searching;

        Assert.Equal(["Stranger"], Names());
        Assert.Null(library.ErrorMessage);
        Assert.False(library.CanRetry);
    }

    [Fact]
    public async Task IncludedKindsShowTheGamesOfAnyOfThem()
    {
        await Open();

        library.Show(GameOwnership.Owned);
        Assert.Equal(["Mine"], Names());

        library.Show(GameOwnership.Shared);
        Assert.Equal(["Borrowed and wanted", "Borrowed"], Names());

        library.Show(GameOwnership.Backburner);
        Assert.Equal(["Wanted", "Borrowed and wanted"], Names());

        library.Show(GameOwnership.Owned | GameOwnership.Shared);
        Assert.Equal(["Borrowed and wanted", "Borrowed", "Mine"], Names());

        library.Show(GameOwnership.Owned | GameOwnership.Backburner);
        Assert.Equal(["Wanted", "Borrowed and wanted", "Mine"], Names());
        Assert.Equal(2, library.ChosenFilterCount);
    }

    [Fact]
    public async Task ExcludedKindsAreLeftOutOfTheIncludedOnes()
    {
        await Open();
        library.Show(GameOwnership.Shared);

        library.Hide(GameOwnership.Backburner);

        Assert.Equal(["Borrowed"], Names());
        Assert.Equal("Shared, no Backburner", library.Ownership.Summary);
    }

    [Fact]
    public async Task GamesAskedForByOwnershipAreShownEvenIfIgnored()
    {
        test.Ignored.Add(1);
        await Open();

        library.Show(GameOwnership.Owned);

        Assert.Equal(["Mine"], Names());
    }

    [Fact]
    public async Task ExcludedKindsAreLeftOutOfTheStoreWhichIsReadFurtherForTheRest()
    {
        Find(6, 1, 2, 3, 4, 5, 6);
        await Open();

        library.Hide(GameOwnership.Owned);
        library.Hide(GameOwnership.Backburner);
        await library.Searching;

        Assert.Equal(["Borrowed", "Stranger", "Dismissed"], Names());
    }

    [Fact]
    public async Task WhatIsLearnedToBelongAfterASearchLeavesItsResultsAndThePageIsFilledAgain()
    {
        uint[] first = [.. Enumerable.Range(101, 50).Select(x => (uint)x)];
        uint[] second = [.. Enumerable.Range(151, 50).Select(x => (uint)x)];
        foreach (uint appId in first.Concat(second))
        {
            test.Add(appId, $"Game {appId}");
        }

        test.Store.Setup(x => x.Search(It.IsAny<StoreSearchQuery>(), It.IsAny<CancellationToken>()))
            .Callback((StoreSearchQuery query, CancellationToken _) => queries.Add(query))
            .ReturnsAsync((StoreSearchQuery query, CancellationToken _) => new StoreSearchPage { AppIds = query.Start == 0 ? first : second, Total = 100 });
        test.Defaults = new() { ExcludedOwnership = GameOwnership.Owned };
        test.Cache.Setup(x => x.Load("user", It.IsAny<CancellationToken>()))
            .ReturnsAsync(new LibrarySnapshot { Account = "user", Country = "CA", Games = [] });
        TaskCompletionSource<SteamSignIn> steam = test.ResumesSlowly();
        Task opening = library.Open(test.Session);
        await library.Searching;
        Assert.Equal(50, library.Games.Count);
        Assert.Single(queries);

        steam.SetResult(test.SignIn([.. first.Take(40).Select(x => new OwnedGame { AppId = x, Name = $"Game {x}" })]));
        await opening;
        await library.Searching;

        Assert.Equal(2, queries.Count);
        Assert.Equal(60, library.Games.Count);
        Assert.Equal(24, library.Page.Cards.Count);
    }

    [Fact]
    public async Task OnlyGamesIgnoredWithoutAnAppraisalAreDismissed()
    {
        test.Add(7, "Disliked", 50);
        test.Ignored.Add(7);
        test.Appraisals[7] = Appraisal.Dislike;
        await Open();

        library.Show(GameOwnership.Dismissed);

        Assert.Equal(["Dismissed"], Names());
    }

    [Fact]
    public async Task AppraisedGamesAreThoseWithAnAppraisalWhateverElseTheyAre()
    {
        test.Add(7, "Disliked", 50);
        test.Ignored.Add(7);
        test.Appraisals[7] = Appraisal.Dislike;
        test.Appraisals[1] = Appraisal.Love;
        test.Appraisals[3] = Appraisal.Like;
        await Open();

        library.Show(GameOwnership.Appraised);
        Assert.Equal(["Wanted", "Disliked", "Mine"], Names().OrderBy(x => x == "Wanted" ? 0 : x == "Disliked" ? 1 : 2));

        library.Hide(GameOwnership.Appraised);
        library.Show(GameOwnership.Owned | GameOwnership.Shared);
        Assert.Equal(["Borrowed and wanted", "Borrowed"], Names());
        Assert.Equal("Owned, Shared, no Appraised", library.Ownership.StatusSummary);
    }

    [Fact]
    public async Task AGameIsAppraisedOnceItHasAnAppraisal()
    {
        await Open();
        library.Show(GameOwnership.Owned);
        IGameEntry game = library.Games.Single();
        Assert.Equal(GameOwnership.Owned, game.Ownership);

        game.Appraisal = Appraisal.Hate;

        Assert.Equal(GameOwnership.Owned | GameOwnership.Appraised, game.Ownership);
    }

    [Fact]
    public async Task DismissedGamesAreLeftOutByExcludingThem()
    {
        test.Ignored.Add(1);
        await Open();
        library.Show(GameOwnership.Owned | GameOwnership.Shared);
        Assert.Equal(["Borrowed and wanted", "Borrowed", "Mine"], Names());

        library.Hide(GameOwnership.Dismissed);

        Assert.Equal(["Borrowed and wanted", "Borrowed"], Names());
    }

    [Fact]
    public async Task IgnoredGamesWithAnAppraisalAreListedByTheAppraisalFilterAlone()
    {
        test.Add(7, "Disliked", 50);
        test.Ignored.Add(7);
        test.Appraisals[7] = Appraisal.Dislike;
        test.Appraisals[1] = Appraisal.Love;
        await Open();

        library.Appraisals.MaximumIndex = (int)Appraisal.Dislike;

        Assert.Equal(["Disliked"], Names());
    }

    [Fact]
    public async Task AGameIsNoLongerDismissedOnceItIsAppraised()
    {
        await Open();
        library.Show(GameOwnership.Dismissed);
        IGameEntry game = library.Games.Single(x => x.AppId == 6);
        Assert.True(game.IsDismissed);

        game.Appraisal = Appraisal.Dislike;

        Assert.False(game.IsDismissed);
        Assert.False(game.CanDismiss);
        Assert.Equal(GameOwnership.None, game.Ownership & GameOwnership.Dismissed);
    }

    [Fact]
    public async Task ChoosingOwnershipLeavesWhatWentWrongInTheRefresh()
    {
        test.Resumes(SignIn() with { Problem = "Some may be missing." });
        await library.Open(test.Session);

        library.Show(GameOwnership.Owned);

        Assert.Equal("Some may be missing.", library.ErrorMessage);
    }

    [Fact]
    public async Task ChoosingOwnershipDropsWhyTheStoreCouldNotBeSearched()
    {
        test.Store.Setup(x => x.Search(It.IsAny<StoreSearchQuery>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new SteamStoreException("Busy."));
        await Open();
        Assert.Equal("Busy.", library.ErrorMessage);

        library.Show(GameOwnership.Owned);

        Assert.Null(library.ErrorMessage);
        Assert.False(library.CanRetry);
    }

    [Fact]
    public async Task RecommendTogglesBetweenTheRecommendationsAndTheGames()
    {
        await Open();

        library.ToggleRecommendationsCommand.Execute(null);
        Assert.True(library.IsRecommendedList);

        library.ToggleRecommendationsCommand.Execute(null);
        Assert.Equal(GameList.All, library.List);
    }

    [Fact]
    public async Task RecommendFromAnInformationScreenReturnsToTheRecommendations()
    {
        await Open();
        library.Show(GameOwnership.Owned);
        IGameEntry game = library.Games[0];
        library.ToggleRecommendationsCommand.Execute(null);
        game.OpenCommand.Execute(null);

        library.ToggleRecommendationsCommand.Execute(null);

        Assert.True(library.IsRecommendedList);
        Assert.True(library.IsBrowsing);
    }

    [Fact]
    public async Task SuggestionsAreNotNarrowedByWhatFiltersTheLists()
    {
        test.Appraisals[1] = Appraisal.Favorite;
        test.Similar[1] = [2, 3, 5];
        await Open();
        library.Hide(GameOwnership.Owned);
        library.Hide(GameOwnership.Shared);
        library.Hide(GameOwnership.Backburner);

        await library.Recommendations.FindCommand.ExecuteAsync(null);

        // Wishlisted games are never suggested, whatever the lists show.
        Assert.Equal(["Borrowed", "Stranger"], library.Recommendations.Page.Cards.Select(x => x.Entry.Name).Order());
        test.Store.Verify(x => x.GetSimilar(1, It.IsAny<IReadOnlyCollection<int>>(), It.IsAny<IReadOnlyCollection<int>>(), 200, "CA", It.IsAny<CancellationToken>()));
    }

    private Task Open()
    {
        test.Resumes(SignIn());
        return library.Open(test.Session);
    }

    private SteamSignIn SignIn()
        => test.SignIn(
            new OwnedGame { AppId = 1, Name = "Mine", LastPlayed = new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero) },
            new OwnedGame { AppId = 2, Name = "Borrowed", IsShared = true, LastPlayed = new DateTimeOffset(2026, 1, 2, 0, 0, 0, TimeSpan.Zero) },
            new OwnedGame { AppId = 4, Name = "Borrowed and wanted", IsShared = true, LastPlayed = new DateTimeOffset(2026, 1, 3, 0, 0, 0, TimeSpan.Zero) });

    private void Find(int total, params uint[] appIds)
        => test.Store.Setup(x => x.Search(It.IsAny<StoreSearchQuery>(), It.IsAny<CancellationToken>()))
            .Callback((StoreSearchQuery query, CancellationToken _) => queries.Add(query))
            .ReturnsAsync(new StoreSearchPage { AppIds = appIds, Total = total });

    private IEnumerable<string> Names()
        => library.Games.Select(x => x.Name);
}
