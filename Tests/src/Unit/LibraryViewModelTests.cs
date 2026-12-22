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
        Assert.Null(library.Status);
        Assert.Null(library.ErrorMessage);
    }

    [Fact]
    public async Task GamesOnlyBrowsedPastWaitLongestToBeDescribed()
    {
        List<QueuedGame> queued = [];
        test.DescriptorStore.Setup(x => x.Enqueue("user", It.IsAny<IReadOnlyList<QueuedGame>>(), It.IsAny<CancellationToken>()))
            .Callback((string _, IReadOnlyList<QueuedGame> games, CancellationToken _) => queued.AddRange(games))
            .Returns(Task.CompletedTask);
        await OpenLibrary(Owned(1, "Alpha", 3));
        test.Found(1, 2);

        library.ClearFilters();
        await library.Searching;

        Assert.Equal(QueuePriority.Library, queued.Last(x => x.AppId == 1).Priority);
        Assert.Equal(QueuePriority.Seen, queued.Last(x => x.AppId == 2).Priority);
    }

    [Fact]
    public async Task TheTreeIsAskedForWithWhatTheGamesShowTheUserLeansToward()
    {
        test.Appraisals[1] = Appraisal.Love;
        test.Appraisals[3] = Appraisal.Hate;
        test.Appraisals[4] = Appraisal.Favorite;
        test.Appraisals[5] = Appraisal.Hate;
        await Open();
        TreeEvidence? told = null;
        test.Describer.Setup(x => x.Revise(It.IsAny<PromptProvider>(), It.IsAny<DescriptorTree>(), It.IsAny<TreeEvidence>(), string.Empty, It.IsAny<CancellationToken>()))
            .Callback((PromptProvider _, DescriptorTree _, TreeEvidence evidence, string _, CancellationToken _) => told = evidence)
            .ReturnsAsync([]);

        await test.Descriptors.Propose(string.Empty, TestContext.Current.CancellationToken);

        Assert.Equal(["Favorite", "Love", "Hate", "Hate"], told!.Games.Select(x => x.Verdict));
        Assert.Equal("Delta", told.Games[0].Name);
        Assert.Contains(("Action", true, 2, 0), told.Trends);
        Assert.Contains(("Horror", false, 0, 2), told.Trends);
    }

    [Fact]
    public async Task TheWishlistIsListedHighestRatedFirst()
    {
        test.Wishlist.AddRange([1, 2]);
        await Open();

        library.Show(GameOwnership.Backburner);

        Assert.Equal(["Gamma", "Delta", "Beta", "Alpha"], Names());
    }

    [Fact]
    public async Task ListsAreFilteredByIncludedAndExcludedTagsAndByName()
    {
        await OpenLibrary(Owned(1, "Alpha", 3), Owned(2, "Beta", 2), Owned(3, "Gamma", 1));

        Choice("Action").IncludeCommand.Execute(null);
        Assert.Equal(["Alpha", "Beta"], Names());

        Choice("Puzzle").ExcludeCommand.Execute(null);
        Assert.Equal(["Alpha"], Names());

        library.ClearFilters();
        library.Show(TestOwnership.InLibrary);
        library.NameFilter = "MM";
        Assert.Equal(["Gamma"], Names());
    }

    [Fact]
    public async Task TheNameCountsAsAChosenFilter()
    {
        await OpenLibrary(Owned(1, "Alpha", 3), Owned(2, "Beta", 2), Owned(3, "Gamma", 1));
        library.ClearFilters();
        library.Show(TestOwnership.InLibrary);
        int chosen = library.ChosenFilterCount;

        library.NameFilter = "  ";
        Assert.Equal(chosen, library.ChosenFilterCount);

        library.NameFilter = "MM";
        Assert.Equal(chosen + 1, library.ChosenFilterCount);
        Assert.Equal(["Gamma"], Names());

        library.NameFilter = string.Empty;
        Assert.Equal(chosen, library.ChosenFilterCount);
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

        Trait("Adult").ExcludeCommand.Execute(null);
        Assert.Equal(["Beta"], Names());

        // A game the store says nothing about has none of the traits.
        library.ClearFilters();
        library.Show(TestOwnership.InLibrary);
        Trait("Singleplayer").ExcludeCommand.Execute(null);
        Assert.Equal(["Beta", "Unknown"], Names());

        Choice("Action").IncludeCommand.Execute(null);
        Assert.Equal(["Beta"], Names());
        Assert.Equal(4, library.ChosenFilterCount);
        Assert.True(library.HasChosenFilters);

        library.ClearFilters();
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
        Assert.Equal("Search Further (500 of 5,000 searched)", library.RetryText);
        Assert.Equal(10, Searches());

        test.Found(5000, 4);
        library.RetryCommand.Execute(null);
        await library.Searching;

        Assert.Equal(["Delta"], Names());
        Assert.Equal("Search Further (1,000 of 5,000 searched)", library.RetryText);
        Assert.Equal(20, Searches());
    }

    [Fact]
    public async Task AllGamesAreSearchedWithTheFiltersAndIncludeIgnoredOnes()
    {
        test.Found(120, 3, 5, 4);
        await Open();
        Choice("Action").IncludeCommand.Execute(null);
        Choice("Horror").ExcludeCommand.Execute(null);
        library.NameFilter = " a ";

        await library.Searching;

        Assert.Equal(["Gamma", "Epsilon", "Delta"], Names());
        Assert.Null(library.Status);
        test.Store.Verify(x => x.Search(It.Is<StoreSearchQuery>(q => q.Term == "a" && q.IncludedTags.SequenceEqual(new[] { 1 }) && q.ExcludedTags.SequenceEqual(new[] { 3 })
            && q.RequiredTraits == GameTraits.None && q.Order == StoreSearchOrder.Rating && q.Start == 0 && q.Count == 50 && q.Country == "CA"), It.IsAny<CancellationToken>()));
    }

    [Fact]
    public async Task ReturningToAllGamesKeepsResultsAndThoseIgnoredSince()
    {
        test.Found(2, 3, 4);
        await Open();
        await library.Searching;
        await library.Games[0].AppraiseCommand.ExecuteAsync(Appraisal.Hate);

        library.ShowCommand.Execute(GameList.Recommended);
        library.ShowCommand.Execute(GameList.All);

        Assert.Equal(["Gamma", "Delta"], Names());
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

        library.Show(GameOwnership.Backburner);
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
    public async Task AGameOnlyOnTheWishlistIsTrackedOnTheBackburner()
    {
        await Open();
        library.Show(GameOwnership.Backburner);
        IGameEntry game = library.Games[0];

        Assert.Equal(Tracking.Backburner, game.Tracking);
        Assert.True(game.IsBackburner);
        Assert.False(game.IsPriority);
        Assert.Equal("Backburner", game.TrackText);
        Assert.Equal(GameOwnership.Backburner, game.Ownership);
    }

    [Fact]
    public async Task UntrackingAWishlistedGameTakesItOffTheWishlist()
    {
        await Open();
        library.Show(GameOwnership.Backburner);
        IGameEntry game = library.Games[0];

        await game.TrackCommand.ExecuteAsync(null);

        test.Account.Verify(x => x.SetWishlisted(test.Web, 3, false, It.IsAny<CancellationToken>()));
        Assert.False(game.IsWishlisted);
        Assert.False(game.IsTracked);
        Assert.Equal("Track", game.TrackText);
        Assert.Contains(game, library.Games);
    }

    [Theory]
    [InlineData("Backburner")]
    [InlineData("Tracked")]
    [InlineData("Priority")]
    public async Task TrackingAGameThatIsNotOwnedWishlistsItAndKeepsTheLevel(string name)
    {
        Tracking level = Enum.Parse<Tracking>(name);
        test.Add(7, "Delta");
        await Open();
        IGameEntry game = ((IRecommendationHost)library).Entry(7);

        await game.TrackCommand.ExecuteAsync(level);

        test.Account.Verify(x => x.SetWishlisted(test.Web, 7, true, It.IsAny<CancellationToken>()), Times.Once);
        test.TrackedStore.Verify(x => x.Set("user", 7, level, It.IsAny<CancellationToken>()), Times.Once);
        Assert.True(game.IsWishlisted);
        Assert.Equal(level, game.Tracking);
        Assert.Equal(level.ToString(), game.TrackText);
        Assert.Equal(Enum.Parse<GameOwnership>(name), game.Ownership);

        await game.TrackCommand.ExecuteAsync(null);

        test.Account.Verify(x => x.SetWishlisted(test.Web, 7, false, It.IsAny<CancellationToken>()), Times.Once);
        test.TrackedStore.Verify(x => x.Set("user", 7, null, It.IsAny<CancellationToken>()), Times.Once);
        Assert.False(game.IsWishlisted);
        Assert.False(game.IsTracked);
        Assert.Empty(test.Tracked);
    }

    [Fact]
    public async Task ChangingTheLevelOfATrackedGameLeavesTheWishlistAlone()
    {
        test.Add(7, "Delta");
        await Open();
        IGameEntry game = ((IRecommendationHost)library).Entry(7);
        await game.TrackCommand.ExecuteAsync(Tracking.Backburner);

        await game.TrackCommand.ExecuteAsync(Tracking.Priority);

        test.Account.Verify(x => x.SetWishlisted(It.IsAny<WebSignIn>(), It.IsAny<uint>(), It.IsAny<bool>(), It.IsAny<CancellationToken>()), Times.Once);
        Assert.Equal(Tracking.Priority, game.Tracking);
        Assert.Equal(Tracking.Priority, test.Tracked[7]);
        Assert.Equal(GameOwnership.Priority, game.Ownership);
    }

    [Fact]
    public async Task ChoosingALevelForAWishlistedGameSavesIt()
    {
        await Open();
        library.Show(GameOwnership.Backburner);
        IGameEntry game = library.Games[0];

        await game.TrackCommand.ExecuteAsync(Tracking.Priority);

        test.Account.Verify(x => x.SetWishlisted(It.IsAny<WebSignIn>(), It.IsAny<uint>(), It.IsAny<bool>(), It.IsAny<CancellationToken>()), Times.Never);
        Assert.Equal(Tracking.Priority, test.Tracked[3]);
        Assert.True(game.IsPriority);
    }

    [Fact]
    public async Task TrackingAnOwnedGameLeavesTheWishlistAlone()
    {
        await OpenLibrary(Owned(1, "Alpha", 1));
        IGameEntry game = library.Games[0];

        await game.TrackCommand.ExecuteAsync(Tracking.Priority);

        Assert.True(game.IsTracked);
        Assert.False(game.IsWishlisted);
        Assert.Equal(Tracking.Priority, Assert.Single(test.Tracked).Value);
        Assert.Equal(GameOwnership.Owned | GameOwnership.Priority, game.Ownership);
        test.Account.Verify(x => x.SetWishlisted(It.IsAny<WebSignIn>(), It.IsAny<uint>(), It.IsAny<bool>(), It.IsAny<CancellationToken>()), Times.Never);

        await game.TrackCommand.ExecuteAsync(null);

        Assert.False(game.IsTracked);
        Assert.Empty(test.Tracked);
        test.Account.Verify(x => x.SetWishlisted(It.IsAny<WebSignIn>(), It.IsAny<uint>(), It.IsAny<bool>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task TrackingASharedGameWishlistsIt()
    {
        await OpenLibrary(Owned(1, "Alpha", 2) with { IsShared = true }, Owned(2, "Beta", 1));

        Assert.Equal(["Alpha", "Beta"], Names());
        Assert.True(library.Games[0].IsShared);
        Assert.True(library.Games[0].WishlistsWhenTracked);
        Assert.Equal("SHARED WITH YOU", library.Games[0].OwnershipText);
        Assert.False(library.Games[1].WishlistsWhenTracked);
        Assert.Equal("IN YOUR LIBRARY", library.Games[1].OwnershipText);

        await library.Games[0].TrackCommand.ExecuteAsync(Tracking.Backburner);

        test.Account.Verify(x => x.SetWishlisted(test.Web, 1, true, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Theory]
    [InlineData("Backburner")]
    [InlineData("Tracked")]
    [InlineData("Priority")]
    public async Task AppraisingATrackedOwnedGameUntracksIt(string level)
    {
        test.Tracked[1] = Enum.Parse<Tracking>(level);
        await OpenLibrary(Owned(1, "Alpha", 1));
        IGameEntry game = library.Games[0];
        Assert.True(game.IsTracked);

        await game.AppraiseCommand.ExecuteAsync(Appraisal.Like);

        Assert.False(game.IsTracked);
        Assert.Equal(Appraisal.Like, game.Appraisal);
        Assert.Empty(test.Tracked);
        test.Account.Verify(x => x.SetWishlisted(It.IsAny<WebSignIn>(), It.IsAny<uint>(), It.IsAny<bool>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task AppraisingAWishlistedGameTakesItOffTheWishlist()
    {
        await Open();
        library.Show(GameOwnership.Backburner);
        IGameEntry game = library.Games.Single(x => x.AppId == 3);

        await game.AppraiseCommand.ExecuteAsync(Appraisal.Dislike);

        test.Account.Verify(x => x.SetWishlisted(test.Web, 3, false, It.IsAny<CancellationToken>()), Times.Once);
        test.Account.Verify(x => x.SetIgnored(test.Web, 3, true, It.IsAny<CancellationToken>()), Times.Once);
        Assert.False(game.IsTracked);
        Assert.False(game.IsWishlisted);
        Assert.Null(library.ErrorMessage);
    }

    [Fact]
    public async Task RemovingAnAppraisalLeavesTheTrackingAlone()
    {
        test.Tracked[1] = Tracking.Priority;
        await OpenLibrary(Owned(1, "Alpha", 1));

        await library.Games[0].AppraiseCommand.ExecuteAsync(null);

        Assert.Equal(Tracking.Priority, library.Games[0].Tracking);
        Assert.Equal(Tracking.Priority, test.Tracked[1]);
    }

    [Fact]
    public async Task ARefusedUntrackingKeepsTheAppraisalAndSaysSo()
    {
        test.Account.Setup(x => x.SetWishlisted(It.IsAny<WebSignIn>(), It.IsAny<uint>(), It.IsAny<bool>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new SteamStoreException("Refused."));
        await Open();
        library.Show(GameOwnership.Backburner);
        IGameEntry game = library.Games.Single(x => x.AppId == 3);

        await game.AppraiseCommand.ExecuteAsync(Appraisal.Love);

        Assert.Equal(Appraisal.Love, game.Appraisal);
        Assert.True(game.IsTracked);
        Assert.Equal("Gamma: Appraised, but still tracked. Refused.", library.ErrorMessage);
    }

    [Fact]
    public async Task ARefusedWishlistChangeLeavesTheGameAsItWas()
    {
        test.Account.Setup(x => x.SetWishlisted(It.IsAny<WebSignIn>(), It.IsAny<uint>(), It.IsAny<bool>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new SteamStoreException("Refused."));
        await Open();
        library.Show(GameOwnership.Backburner);

        await library.Games[0].TrackCommand.ExecuteAsync(null);

        Assert.True(library.Games[0].IsWishlisted);
        Assert.True(library.Games[0].IsTracked);
        Assert.Equal("Gamma: Still tracked. Refused.", library.ErrorMessage);
        test.TrackedStore.Verify(x => x.Set(It.IsAny<string>(), It.IsAny<uint>(), It.IsAny<Tracking?>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task ATrackedGameThatCannotBeSavedIsNotTracked()
    {
        test.TrackedStore.Setup(x => x.Set("user", It.IsAny<uint>(), It.IsAny<Tracking?>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new IOException("Disk full."));
        await OpenLibrary(Owned(1, "Alpha", 1));

        await library.Games[0].TrackCommand.ExecuteAsync(Tracking.Backburner);

        Assert.False(library.Games[0].IsTracked);
        Assert.Equal("Alpha: Not tracked. Disk full.", library.ErrorMessage);
    }

    [Fact]
    public async Task GamesSavedAsTrackedAreListedByLevelOnTheNextOpen()
    {
        test.Tracked[1] = Tracking.Priority;
        test.Tracked[2] = Tracking.Backburner;
        await OpenLibrary(Owned(1, "Alpha", 1), Owned(2, "Beta", 1), Owned(3, "Gamma", 1));

        library.Show(GameOwnership.Priority);
        Assert.Equal(["Alpha"], Names());
        Assert.Equal(Tracking.Priority, library.Games[0].SavedTracking);

        library.Show(GameOwnership.Backburner);
        Assert.Contains("Beta", Names());
        Assert.DoesNotContain("Alpha", Names());
    }

    [Fact]
    public async Task TrackedGamesCannotBeChangedWhenTheyCouldNotBeRead()
    {
        test.TrackedStore.Setup(x => x.Load("user", It.IsAny<CancellationToken>())).ThrowsAsync(new InvalidDataException("Damaged."));
        await OpenLibrary(Owned(1, "Alpha", 1));

        Assert.False(library.Games[0].TrackCommand.CanExecute(Tracking.Priority));
        Assert.Contains("Your tracked games could not be read. Damaged.", library.ErrorMessage);
    }

    [Fact]
    public async Task WithoutAWebSignInTheOwnedGamesStillShowButNothingCanChange()
    {
        test.Resumes(new() { Games = [Owned(1, "Alpha", 1)] });

        await library.Open(test.Session);
        library.Show(TestOwnership.InLibrary);

        Assert.Equal(["Alpha"], Names());
        Assert.False(library.Games[0].TrackCommand.CanExecute(null));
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
        library.Show(GameOwnership.Backburner);
        Assert.Equal(["Alpha"], Names());
        library.Show(GameOwnership.None);
        library.Appraisals.MaximumIndex = (int)Appraisal.Favorite;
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
        Assert.True(library.Games[0].TrackCommand.CanExecute(null));
    }

    [Fact]
    public async Task UnreadableListsStillLeaveTheGamesWithTheirInformation()
    {
        test.Account.Setup(x => x.GetLists(It.IsAny<WebSignIn>(), It.IsAny<CancellationToken>())).ThrowsAsync(new SteamStoreException("No lists."));

        await OpenLibrary(Owned(1, "Alpha", 1));

        Assert.Equal("No lists.", library.ErrorMessage);
        Assert.Equal("Action", library.Games[0].TagsText);
        Assert.False(library.Games[0].TrackCommand.CanExecute(null));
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
        library.ShowCommand.Execute(GameList.Recommended);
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

    [Fact]
    public async Task TheBreadcrumbNamesTheScreensLeadingToAGamesInformation()
    {
        await OpenLibrary(Owned(1, "Alpha", 1));
        Assert.Equal("Curator", library.Breadcrumb);
        Assert.False(library.CanGoBack);
        IGameEntry game = library.Games[0];

        library.ShowCommand.Execute(GameList.Recommended);
        game.OpenCommand.Execute(null);

        Assert.Equal("Curator > Recommend > Alpha", library.Breadcrumb);
        library.BackCommand.Execute(null);
        Assert.Equal("Curator > Recommend", library.Breadcrumb);
        Assert.Null(library.Details);
        library.BackCommand.Execute(null);
        Assert.Equal("Curator", library.Breadcrumb);
        Assert.False(library.CanGoBack);
    }

    [Fact]
    public async Task GoingBackFromAGameOfTheGamesListReturnsThere()
    {
        await OpenLibrary(Owned(1, "Alpha", 1));
        library.Games[0].OpenCommand.Execute(null);
        Assert.Equal("Curator > Alpha", library.Breadcrumb);
        Assert.True(library.CanGoBack);

        library.BackCommand.Execute(null);

        Assert.True(library.IsBrowsing);
        Assert.Equal("Curator", library.Breadcrumb);
    }

    [Theory]
    [InlineData("Taste")]
    [InlineData("Settings")]
    public async Task TheScreensOfTheAccountMenuLeadBackToTheGames(string screen)
    {
        await OpenLibrary(Owned(1, "Alpha", 1));
        library.ShowCommand.Execute(GameList.Recommended);
        List<string?> changed = [];
        library.PropertyChanged += (_, args) => changed.Add(args.PropertyName);

        (screen == "Taste" ? library.ShowTasteCommand : library.ShowSettingsCommand).Execute(null);

        Assert.Equal($"Curator > {screen}", library.Breadcrumb);
        Assert.Equal(screen == "Settings", library.IsSettingsShown);
        Assert.False(library.IsBrowsing);
        Assert.True(library.CanGoBack);
        Assert.Contains(nameof(library.Breadcrumb), changed);

        library.BackCommand.Execute(null);

        Assert.True(library.IsBrowsing);
        Assert.False(library.IsSettingsShown);
        Assert.Null(library.Taste);
        Assert.Equal(GameList.All, library.List);
        Assert.False(library.CanGoBack);
    }

    [Fact]
    public async Task ClosingLeavesTheSettings()
    {
        await OpenLibrary(Owned(1, "Alpha", 1));
        library.ShowSettingsCommand.Execute(null);

        library.Close();

        Assert.False(library.IsSettingsShown);
        Assert.Equal("Curator", library.Breadcrumb);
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
