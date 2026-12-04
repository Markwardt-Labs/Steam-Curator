namespace Markwardt.SteamCurator.Tests;

public sealed class LibraryViewModelTests
{
    private readonly TestLibrary test = new();
    private readonly LibraryViewModel library;

    public LibraryViewModelTests()
    {
        test.Add(1, "Alpha", 70, 100, 1);
        test.Add(2, "Beta", 90, 100, 1, 2);
        test.Add(3, "Gamma", 99, 5000, 2, 3);
        test.Add(4, "Delta", 95, 5000, 1);
        test.Add(5, "Epsilon", 50, 10, 3);
        test.Wishlist.AddRange([3, 4]);
        test.Ignored.Add(5);
        library = test.Create();
    }

    [Fact]
    public async Task OwnedGamesAreListedMostRecentlyPlayedFirst()
    {
        await OpenLibrary(Owned(1, "Alpha", 3), Owned(2, "Beta", 9), new OwnedGame { AppId = 9, Name = "Never" });

        Assert.Equal(["Beta", "Alpha", "Never"], Names());
        Assert.Equal("3 games", library.Summary);
        Assert.Equal("Your games", library.Title);
        Assert.Null(library.Status);
        Assert.Null(library.ErrorMessage);
    }

    [Fact]
    public async Task TheWishlistIsListedHighestRatedFirst()
    {
        test.Wishlist.AddRange([1, 2]);
        await Open();

        library.Show(GameOwnership.Wishlisted);

        Assert.Equal(["Gamma", "Delta", "Beta", "Alpha"], Names());
        Assert.Equal("Your wishlist", library.Title);
    }

    [Fact]
    public async Task TheIgnoredListShowsIgnoredGames()
    {
        await Open();

        library.ShowCommand.Execute(GameList.Ignored);

        Assert.Equal(["Epsilon"], Names());
        Assert.Equal("Unignore", library.Games[0].IgnoreText);
    }

    [Fact]
    public async Task ListsAreFilteredByIncludedAndExcludedTagsAndByName()
    {
        await OpenLibrary(Owned(1, "Alpha", 3), Owned(2, "Beta", 2), Owned(3, "Gamma", 1));

        Choice("Action").IncludeCommand.Execute(null);
        Assert.Equal(["Alpha", "Beta"], Names());

        Choice("Puzzle").ExcludeCommand.Execute(null);
        Assert.Equal(["Alpha"], Names());
        Assert.Equal("1 of 3 games", library.Summary);

        library.ClearFiltersCommand.Execute(null);
        library.Show(TestOwnership.InLibrary);
        library.NameFilter = "MM";
        Assert.Equal(["Gamma"], Names());
    }

    [Fact]
    public async Task TheNameCountsAsAChosenFilterAndIsClearedWithTheRest()
    {
        await OpenLibrary(Owned(1, "Alpha", 3), Owned(2, "Beta", 2), Owned(3, "Gamma", 1));
        library.ClearFiltersCommand.Execute(null);
        library.Show(TestOwnership.InLibrary);
        int chosen = library.ChosenFilterCount;

        library.NameFilter = "  ";
        Assert.Equal(chosen, library.ChosenFilterCount);

        library.NameFilter = "MM";
        Assert.Equal(chosen + 1, library.ChosenFilterCount);
        Assert.Equal(["Gamma"], Names());

        library.ClearFiltersCommand.Execute(null);
        Assert.Empty(library.NameFilter);
        Assert.Equal(0, library.ChosenFilterCount);
        Assert.False(library.HasChosenFilters);
    }

    [Fact]
    public async Task ListsAreFilteredByIncludedAndExcludedTraitsAlongsideTags()
    {
        test.Trait(1, GameTraits.SinglePlayer);
        test.Trait(2, GameTraits.Multiplayer | GameTraits.CoOp);
        test.Trait(3, GameTraits.SinglePlayer | GameTraits.Multiplayer | GameTraits.Adult);
        await OpenLibrary(Owned(1, "Alpha", 4), Owned(2, "Beta", 3), Owned(3, "Gamma", 2), Owned(9, "Unknown", 1));

        Trait("Multiplayer").IncludeCommand.Execute(null);
        Assert.Equal(["Beta", "Gamma"], Names());
        Assert.Equal("2 of 4 games", library.Summary);

        Trait("Adult").ExcludeCommand.Execute(null);
        Assert.Equal(["Beta"], Names());

        // A game the store says nothing about has none of the traits.
        library.ClearFiltersCommand.Execute(null);
        library.Show(TestOwnership.InLibrary);
        Trait("Singleplayer").ExcludeCommand.Execute(null);
        Assert.Equal(["Beta", "Unknown"], Names());

        Choice("Action").IncludeCommand.Execute(null);
        Assert.Equal(["Beta"], Names());
        Assert.Equal(4, library.ChosenFilterCount);
        Assert.True(library.HasChosenFilters);

        library.ClearFiltersCommand.Execute(null);
        Assert.Equal(0, library.ChosenFilterCount);
        library.Show(TestOwnership.InLibrary);
        Assert.Equal(4, library.Games.Count);
        Assert.False(Trait("Singleplayer").IsExcluded);
    }

    [Fact]
    public async Task TraitsAreNotCarriedOverToTheNextAccount()
    {
        await Open();
        Trait("Cooperative").IncludeCommand.Execute(null);

        await Open();

        Assert.False(library.HasChosenFilters);
        Assert.Equal(GameTraits.None, library.Traits.Included);
    }

    [Fact]
    public async Task AllGamesRequireTraitsOfTheStoreAndLeaveExcludedOnesOutHere()
    {
        test.Trait(3, GameTraits.CoOp);
        test.Trait(4, GameTraits.CoOp | GameTraits.Multiplayer);
        test.Found(2, 3, 4);
        await Open();
        Trait("Cooperative").IncludeCommand.Execute(null);
        Trait("Multiplayer").ExcludeCommand.Execute(null);

        await library.Searching;

        Assert.Equal(["Gamma"], Names());
        Assert.Equal("Up to 2 games", library.Summary);
        Assert.False(library.CanRetry);
        test.Store.Verify(x => x.Search(It.Is<StoreSearchQuery>(q => q.Term == string.Empty && q.RequiredTraits == GameTraits.CoOp && q.Start == 0 && q.Count == 50 && q.Country == "CA"), It.IsAny<CancellationToken>()));
    }

    [Fact]
    public async Task AllGamesStopReadingWhenFiltersLeaveTooFewAndCanReadFurther()
    {
        test.Trait(3, GameTraits.SinglePlayer);
        test.Found(5000, 3);
        await Open();
        test.Store.Invocations.Clear();
        Trait("Singleplayer").ExcludeCommand.Execute(null);

        await library.Searching;

        Assert.Empty(library.Games);
        Assert.Null(library.Status);
        Assert.Null(library.ErrorMessage);
        Assert.True(library.CanRetry);
        Assert.Equal("Search further (500 of 5,000 searched)", library.RetryText);
        Assert.Equal(10, Searches());

        test.Found(5000, 4);
        library.RetryCommand.Execute(null);
        await library.Searching;

        Assert.Equal(["Delta"], Names());
        Assert.Equal("Search further (1,000 of 5,000 searched)", library.RetryText);
        Assert.Equal(20, Searches());
    }

    [Fact]
    public async Task AllGamesAreSearchedWithTheFiltersAndWithoutIgnoredOnes()
    {
        test.Found(120, 3, 5, 4);
        await Open();
        Choice("Action").IncludeCommand.Execute(null);
        Choice("Horror").ExcludeCommand.Execute(null);
        library.NameFilter = " a ";

        await library.Searching;

        Assert.Equal(["Gamma", "Delta"], Names());
        Assert.Equal("120 games", library.Summary);
        Assert.Null(library.Status);
        test.Store.Verify(x => x.Search(It.Is<StoreSearchQuery>(q => q.Term == "a" && q.IncludedTags.SequenceEqual(new[] { 1 }) && q.ExcludedTags.SequenceEqual(new[] { 3 })
            && q.RequiredTraits == GameTraits.None && q.Order == StoreSearchOrder.Rating && q.Start == 0 && q.Count == 50 && q.Country == "CA"), It.IsAny<CancellationToken>()));
    }

    [Fact]
    public async Task ClearingTheNameWithOtherFiltersSearchesOnceForBoth()
    {
        test.Found(2, 3, 4);
        await Open();
        Choice("Action").IncludeCommand.Execute(null);
        library.NameFilter = "a";
        await library.Searching;
        test.Store.Invocations.Clear();

        library.ClearFiltersCommand.Execute(null);
        await library.Searching;

        test.Store.Verify(x => x.Search(It.Is<StoreSearchQuery>(q => q.Term == string.Empty && q.IncludedTags.Count == 0), It.IsAny<CancellationToken>()), Times.Once);
        Assert.Single(test.Store.Invocations, x => x.Method.Name == nameof(ISteamStore.Search));
    }

    [Fact]
    public async Task ReturningToAllGamesKeepsResultsLessNewlyIgnoredOnes()
    {
        test.Found(2, 3, 4);
        await Open();
        await library.Searching;
        await library.Games[0].ToggleIgnoreCommand.ExecuteAsync(null);
        Assert.Equal(2, library.Games.Count);

        library.ShowCommand.Execute(GameList.Ignored);
        library.ShowCommand.Execute(GameList.All);

        Assert.Equal(["Delta"], Names());
        Assert.Single(test.Store.Invocations, x => x.Method.Name == nameof(ISteamStore.Search));
    }

    [Fact]
    public async Task LeavingAllGamesDuringASearchClearsItsStatus()
    {
        test.Store
            .Setup(x => x.Search(It.IsAny<StoreSearchQuery>(), It.IsAny<CancellationToken>()))
            .Returns(async (StoreSearchQuery _, CancellationToken cancellation) =>
            {
                await Task.Delay(Timeout.Infinite, cancellation);
                return new StoreSearchPage { AppIds = [], Total = 0 };
            });
        await Open();
        Assert.NotNull(library.Status);

        library.Show(GameOwnership.Wishlisted);
        await library.Searching;

        Assert.Null(library.Status);
        Assert.Equal(["Gamma", "Delta"], Names());
    }

    [Fact]
    public async Task AFailedSearchIsShownAndCanBeRetried()
    {
        test.Store
            .Setup(x => x.Search(It.IsAny<StoreSearchQuery>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new SteamStoreException("Busy."));
        await Open();

        await library.Searching;
        Assert.Equal("Busy.", library.ErrorMessage);
        Assert.True(library.CanRetry);

        test.Found(1, 3);
        library.RetryCommand.Execute(null);
        await library.Searching;
        Assert.Equal(["Gamma"], Names());
        Assert.Null(library.ErrorMessage);
    }

    [Fact]
    public async Task ButtonsChangeTheWishlistAndIgnoredGamesOnSteam()
    {
        await Open();
        library.Show(GameOwnership.Wishlisted);
        IGameEntry game = library.Games[0];

        await game.ToggleWishlistCommand.ExecuteAsync(null);
        await game.ToggleIgnoreCommand.ExecuteAsync(null);

        test.Account.Verify(x => x.SetWishlisted(test.Web, 3, false, It.IsAny<CancellationToken>()));
        test.Account.Verify(x => x.SetIgnored(test.Web, 3, true, It.IsAny<CancellationToken>()));
        Assert.False(game.IsWishlisted);
        Assert.True(game.IsIgnored);
        Assert.Contains(game, library.Games);

        library.ShowCommand.Execute(GameList.Ignored);
        Assert.Equal(["Epsilon", "Gamma"], Names());
    }

    [Fact]
    public async Task ARefusedChangeLeavesTheGameAsItWas()
    {
        test.Account.Setup(x => x.SetWishlisted(It.IsAny<WebSignIn>(), It.IsAny<uint>(), It.IsAny<bool>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new SteamStoreException("Refused."));
        await Open();
        library.Show(GameOwnership.Wishlisted);

        await library.Games[0].ToggleWishlistCommand.ExecuteAsync(null);

        Assert.True(library.Games[0].IsWishlisted);
        Assert.Equal("Gamma: Refused.", library.ErrorMessage);
    }

    [Fact]
    public async Task OwnedGamesCannotBeAddedToTheWishlist()
    {
        await OpenLibrary(Owned(1, "Alpha", 1));

        Assert.False(library.Games[0].CanWishlist);
        Assert.True(library.Games[0].ToggleIgnoreCommand.CanExecute(null));
    }

    [Fact]
    public async Task SharedGamesAreListedAndCanStillBeWishlisted()
    {
        await OpenLibrary(Owned(1, "Alpha", 2) with { IsShared = true }, Owned(2, "Beta", 1));

        Assert.Equal(["Alpha", "Beta"], Names());
        Assert.True(library.Games[0].IsShared);
        Assert.True(library.Games[0].CanWishlist);
        Assert.Equal("SHARED WITH YOU", library.Games[0].OwnershipText);
        Assert.False(library.Games[1].CanWishlist);
        Assert.Equal("IN YOUR LIBRARY", library.Games[1].OwnershipText);
    }

    [Fact]
    public async Task WithoutAWebSignInTheOwnedGamesStillShowButNothingCanChange()
    {
        test.Resumes(new() { Games = [Owned(1, "Alpha", 1)] });

        await library.Open(test.Session);
        library.Show(TestOwnership.InLibrary);

        Assert.Equal(["Alpha"], Names());
        Assert.False(library.Games[0].ToggleIgnoreCommand.CanExecute(null));
        Assert.Contains("unavailable", library.ErrorMessage);
        test.Account.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task RefreshRereadsAllThreeLists()
    {
        await OpenLibrary(Owned(1, "Alpha", 1));
        test.Resumes(test.SignIn(Owned(2, "Beta", 1)));
        test.Wishlist.Clear();
        test.Wishlist.Add(1);
        test.Ignored.Clear();

        await library.RefreshCommand.ExecuteAsync(null);

        Assert.Equal(["Beta"], Names());
        library.Show(GameOwnership.Wishlisted);
        Assert.Equal(["Alpha"], Names());
        library.ShowCommand.Execute(GameList.Ignored);
        Assert.Empty(library.Games);
    }

    [Fact]
    public async Task AFailedRefreshKeepsWhatWasLoaded()
    {
        await OpenLibrary(Owned(1, "Alpha", 1));
        test.Library.Setup(x => x.Resume(test.Session, It.IsAny<IProgress<string>>(), It.IsAny<Action<SteamSignIn>>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new SteamLibraryException("Offline."));

        await library.RefreshCommand.ExecuteAsync(null);

        Assert.Equal(["Alpha"], Names());
        Assert.Equal("Offline.", library.ErrorMessage);
        Assert.True(library.Games[0].ToggleIgnoreCommand.CanExecute(null));
    }

    [Fact]
    public async Task UnreadableListsStillLeaveTheGamesWithTheirInformation()
    {
        test.Account.Setup(x => x.GetLists(It.IsAny<WebSignIn>(), It.IsAny<CancellationToken>())).ThrowsAsync(new SteamStoreException("No lists."));

        await OpenLibrary(Owned(1, "Alpha", 1));

        Assert.Equal("No lists.", library.ErrorMessage);
        Assert.Equal("Action", library.Games[0].TagsText);
        Assert.False(library.Games[0].ToggleIgnoreCommand.CanExecute(null));
    }

    [Fact]
    public async Task ARejectedSessionIsReported()
    {
        await Open();
        test.Library.Setup(x => x.Resume(test.Session, It.IsAny<IProgress<string>>(), It.IsAny<Action<SteamSignIn>>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new SteamLibraryException("Expired.", isSessionRejected: true));
        string? rejected = null;
        library.SessionRejected += message => rejected = message;

        await library.RefreshCommand.ExecuteAsync(null);

        Assert.Equal("Expired.", rejected);
    }

    [Fact]
    public async Task TheFilterSidebarIsOpenUntilCollapsedAndAgainForTheNextAccount()
    {
        Assert.True(library.AreFiltersOpen);
        await Open();
        Assert.True(library.AreFiltersOpen);

        library.ToggleFiltersCommand.Execute(null);
        library.ShowCommand.Execute(GameList.Ignored);
        await library.RefreshCommand.ExecuteAsync(null);
        Assert.False(library.AreFiltersOpen);

        library.Close();
        Assert.True(library.AreFiltersOpen);
    }

    [Fact]
    public async Task ClosingForgetsTheAccount()
    {
        await OpenLibrary(Owned(1, "Alpha", 1));
        Choice("Action").IncludeCommand.Execute(null);

        library.Close();

        Assert.Empty(library.Games);
        Assert.Empty(library.Summary);
        Assert.False(library.Tags.HasChosen);
        Assert.Equal(GameOwnership.None, library.Ownership.Included);
        await library.RefreshCommand.ExecuteAsync(null);
        test.Library.Verify(
            x => x.Resume(test.Session, It.IsAny<IProgress<string>>(), It.IsAny<Action<SteamSignIn>>(), It.IsAny<CancellationToken>()),
            Times.Once);
    }

    [Fact]
    public async Task OpeningAGameShowsItsDetailsUntilClosed()
    {
        test.Store.Setup(x => x.GetDetails(1, "CA", It.IsAny<CancellationToken>()))
            .ReturnsAsync(new StoreGameDetails { Game = new() { AppId = 1, Name = "Alpha", TagIds = [1] }, ShortDescription = "About" });
        await OpenLibrary(Owned(1, "Alpha", 1));

        library.Games[0].OpenCommand.Execute(null);

        Assert.Equal("About", library.Details!.Details!.ShortDescription);
        Assert.Equal(["Action"], library.Details.Tags);
        library.CloseDetailsCommand.Execute(null);
        Assert.Null(library.Details);
    }

    [Fact]
    public async Task LeavingTheInformationScreenStopsItsVideo()
    {
        test.Store.Setup(x => x.GetDetails(It.IsAny<uint>(), "CA", It.IsAny<CancellationToken>()))
            .ReturnsAsync(new StoreGameDetails
            {
                Game = new() { AppId = 1, Name = "Alpha" },
                Media = [new() { ThumbnailUrl = "small", ImageUrl = "large", VideoUrl = "video" }]
            });
        Mock<IVideoPlayback> playback = new();
        test.Videos.Setup(x => x.Play("video")).Returns(playback.Object);
        await OpenLibrary(Owned(1, "Alpha", 2), Owned(2, "Beta", 1));
        library.Games[0].OpenCommand.Execute(null);
        library.Details!.Gallery!.PlayPauseCommand.Execute(null);

        library.CloseDetailsCommand.Execute(null);

        playback.Verify(x => x.Dispose(), Times.Once);

        library.Games[0].OpenCommand.Execute(null);
        library.Details!.Gallery!.PlayPauseCommand.Execute(null);
        library.Games[1].OpenCommand.Execute(null);

        playback.Verify(x => x.Dispose(), Times.Exactly(2));
    }

    [Fact]
    public async Task SaysWhenTheOwnedGamesMayBeIncomplete()
    {
        test.Resumes(test.SignIn(Owned(1, "Alpha", 1)) with { Problem = "Some may be missing." });

        await library.Open(test.Session);
        library.Show(TestOwnership.InLibrary);

        Assert.Equal(["Alpha"], Names());
        Assert.Equal("Some may be missing.", library.ErrorMessage);
    }

    [Fact]
    public async Task SavedAppraisalsAreShownAndChangesAreSaved()
    {
        test.Appraisals[1] = Appraisal.Love;
        await OpenLibrary(Owned(1, "Alpha", 2), Owned(2, "Beta", 1));
        IGameEntry alpha = library.Games[0];
        Assert.Equal("Love", alpha.AppraisalText);
        Assert.True(alpha.IsLiked);

        await alpha.AppraiseCommand.ExecuteAsync(Appraisal.Hate);
        await library.Games[1].AppraiseCommand.ExecuteAsync(Appraisal.Favorite);

        test.AppraisalStore.Verify(x => x.Set("user", 1, Appraisal.Hate, It.IsAny<CancellationToken>()));
        test.AppraisalStore.Verify(x => x.Set("user", 2, Appraisal.Favorite, It.IsAny<CancellationToken>()));
        Assert.True(alpha.IsDisliked);

        await alpha.AppraiseCommand.ExecuteAsync(null);
        test.AppraisalStore.Verify(x => x.Set("user", 1, null, It.IsAny<CancellationToken>()));
        Assert.Equal("Appraise", alpha.AppraisalText);
        Assert.False(alpha.IsLiked);
        Assert.False(alpha.IsDisliked);
    }

    [Fact]
    public async Task AppraisalsDoNotNeedAWebSignIn()
    {
        test.Resumes(new() { Games = [Owned(1, "Alpha", 1)] });

        await library.Open(test.Session);
        library.Show(TestOwnership.InLibrary);

        Assert.True(library.Games[0].AppraiseCommand.CanExecute(Appraisal.Like));
    }

    [Fact]
    public async Task AFailedSaveLeavesTheAppraisalAsItWas()
    {
        test.AppraisalStore.Setup(x => x.Set(It.IsAny<string>(), It.IsAny<uint>(), It.IsAny<Appraisal?>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new IOException("Disk full."));
        await OpenLibrary(Owned(1, "Alpha", 1));

        await library.Games[0].AppraiseCommand.ExecuteAsync(Appraisal.Like);

        Assert.Null(library.Games[0].Appraisal);
        Assert.Equal("Alpha: the appraisal could not be saved. Disk full.", library.ErrorMessage);
    }

    [Fact]
    public async Task UnreadableAppraisalsCannotBeChangedUntilARefreshReadsThem()
    {
        test.AppraisalStore.Setup(x => x.Load("user", It.IsAny<CancellationToken>())).ThrowsAsync(new InvalidDataException("Damaged."));
        await OpenLibrary(Owned(1, "Alpha", 1));

        Assert.Equal("Your appraisals could not be read. Damaged.", library.ErrorMessage);
        Assert.False(library.Games[0].AppraiseCommand.CanExecute(Appraisal.Like));
        Assert.False(library.Recommendations.FindCommand.CanExecute(null));

        test.AppraisalStore.Setup(x => x.Load("user", It.IsAny<CancellationToken>())).ReturnsAsync(new Dictionary<uint, Appraisal> { [1] = Appraisal.Like });
        test.Resumes(test.SignIn(Owned(1, "Alpha", 1)));
        await library.RefreshCommand.ExecuteAsync(null);

        Assert.Equal("Like", library.Games[0].AppraisalText);
        Assert.True(library.Games[0].AppraiseCommand.CanExecute(null));
        Assert.True(library.Recommendations.FindCommand.CanExecute(null));
    }

    private Task Open(params OwnedGame[] games)
    {
        test.Resumes(test.SignIn(games));
        return library.Open(test.Session);
    }

    private async Task OpenLibrary(params OwnedGame[] games)
    {
        await Open(games);
        library.Show(TestOwnership.InLibrary);
    }

    private IEnumerable<string> Names()
        => library.Games.Select(x => x.Name);

    private ITagChoice Choice(string name)
        => library.Tags.Choices.Single(x => x.Name == name);

    private ITagChoice Trait(string name)
        => library.Traits.Choices.Single(x => x.Name == name);

    private int Searches()
        => test.Store.Invocations.Count(x => x.Method.Name == nameof(ISteamStore.Search));

    private OwnedGame Owned(uint appId, string name, int day)
        => new() { AppId = appId, Name = name, LastPlayed = new DateTimeOffset(2026, 1, day, 12, 0, 0, TimeSpan.Zero) };
}
