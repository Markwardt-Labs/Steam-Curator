namespace Markwardt.SteamCurator.Tests;

public sealed class LibraryRefreshTests
{
    private readonly TestLibrary test = new();
    private readonly LibraryViewModel library;

    public LibraryRefreshTests()
    {
        test.Add(1, "Alpha", 70, 100, 1);
        test.Add(2, "Beta", 90, 100, 1);
        test.Add(3, "Gamma", 99, 5000, 2);
        test.Add(4, "Delta", 95, 5000, 1);
        test.Defaults = new() { IncludedOwnership = TestOwnership.InLibrary };
        library = test.Create();
    }

    [Fact]
    public async Task SavedListsShowBeforeSteamAnswersAndAreThenChangedInPlace()
    {
        Cached(Snapshot(Owned(1, "Alpha", 2), Owned(2, "Beta", 1)));
        TaskCompletionSource<SteamSignIn> steam = test.ResumesSlowly();

        Task opening = library.Open(test.Session);

        Assert.Equal(["Alpha", "Beta"], Names());
        Assert.Equal("Action", library.Games[0].TagsText);
        Assert.NotNull(library.Status);
        Assert.True(library.Recommendations.FindCommand.CanExecute(null));
        Assert.True(library.Games[0].AppraiseCommand.CanExecute(null));

        // Changing Steam needs the sign in, which has not happened yet.
        Assert.False(library.Games[0].TrackCommand.CanExecute(null));
        ObservableCollection<IGameCard> cards = library.Page.Cards;
        IGameCard beta = cards[1];

        steam.SetResult(test.SignIn(Owned(2, "Beta", 1), Owned(4, "Delta", 3)));
        await opening;

        Assert.Same(cards, library.Page.Cards);
        Assert.Same(beta, library.Page.Cards[1]);
        Assert.Equal(["Delta", "Beta"], library.Page.Cards.Select(x => x.Entry.Name));
        Assert.Equal(["Delta", "Beta"], Names());
        Assert.Null(library.Status);
    }

    [Fact]
    public async Task EarlyGamesAreShownAndUsableWhileTheRestIsLookedUp()
    {
        Cached(Snapshot(Owned(1, "Alpha", 2) with { IsShared = true }));
        TaskCompletionSource<SteamSignIn> steam = test.ResumesSlowly(test.SignIn(Owned(2, "Beta", 1)));

        Task opening = library.Open(test.Session);

        // Nothing is removed yet: a shared game is only known once everything has been looked up.
        Assert.Equal(["Alpha", "Beta"], Names());
        Assert.True(library.Games[0].TrackCommand.CanExecute(null));
        Assert.NotNull(library.Status);
        Assert.False(opening.IsCompleted);

        steam.SetResult(test.SignIn(Owned(2, "Beta", 1), Owned(4, "Delta", 3)));
        await opening;

        Assert.Equal(["Delta", "Beta"], Names());
    }

    [Fact]
    public async Task AnIncompleteReadRemovesNothing()
    {
        Cached(Snapshot(Owned(1, "Alpha", 2)));
        test.Resumes(test.SignIn(Owned(2, "Beta", 1)) with { Problem = "Shared games are missing." });

        await library.Open(test.Session);

        Assert.Equal(["Alpha", "Beta"], Names());
        Assert.Equal("Shared games are missing.", library.ErrorMessage);
    }

    [Fact]
    public async Task AFailureAfterTheEarlyGamesKeepsThemAndIsShown()
    {
        TaskCompletionSource<SteamSignIn> steam = test.ResumesSlowly(test.SignIn(Owned(2, "Beta", 1)));
        Task opening = library.Open(test.Session);

        steam.SetException(new SteamLibraryException("Lost."));
        await opening;

        Assert.Equal(["Beta"], Names());
        Assert.Equal("Lost.", library.ErrorMessage);
        Assert.Null(library.Status);
    }

    [Fact]
    public async Task ChangesMadeWhileTheListsAreBeingReadAreKept()
    {
        Cached(Snapshot() with { Lists = new() { Wishlist = [3], Ignored = [] } });
        TaskCompletionSource<AccountLists> lists = new();
        test.Account.Setup(x => x.GetLists(It.IsAny<WebSignIn>(), It.IsAny<CancellationToken>())).Returns(lists.Task);
        TaskCompletionSource<SteamSignIn> steam = test.ResumesSlowly(test.SignIn());
        Task opening = library.Open(test.Session);
        library.Show(GameOwnership.Backburner);
        IGameEntry gamma = library.Games.Single();

        await gamma.TrackCommand.ExecuteAsync(null);
        lists.SetResult(new() { Wishlist = [3, 4], Ignored = [] });
        steam.SetResult(test.SignIn());
        await opening;

        Assert.False(gamma.IsWishlisted);

        // Its row stays, as it was the user who took it off, and the game wishlisted elsewhere appears.
        Assert.Equal(["Gamma", "Delta"], Names());
        library.Show(TestOwnership.InLibrary);
        library.Show(GameOwnership.Backburner);
        Assert.Equal(["Delta"], Names());
    }

    [Fact]
    public async Task AGameRemovedElsewhereLeavesTheShownList()
    {
        test.Wishlist.AddRange([3, 4]);
        test.Resumes(test.SignIn());
        await library.Open(test.Session);
        library.Show(GameOwnership.Backburner);
        ObservableCollection<IGameCard> cards = library.Page.Cards;
        test.Wishlist.Clear();
        test.Wishlist.AddRange([4, 2]);

        await library.RefreshCommand.ExecuteAsync(null);

        Assert.Same(cards, library.Page.Cards);
        Assert.Equal(["Delta", "Beta"], Names());
    }

    [Fact]
    public async Task NewlyWishlistedGamesAppearOnceTheStoreHasBeenAskedAboutThem()
    {
        test.Wishlist.AddRange([3, 99]);
        TaskCompletionSource<IReadOnlyList<StoreGame>> info = new();
        test.Store.Setup(x => x.GetGames(It.IsAny<IReadOnlyCollection<uint>>(), It.IsAny<string>(), It.IsAny<CancellationToken>())).Returns(info.Task);
        test.Resumes(test.SignIn());
        Task opening = library.Open(test.Session);
        library.Show(GameOwnership.Backburner);
        Assert.Empty(library.Games);

        info.SetResult([new() { AppId = 3, Name = "Gamma" }]);
        await opening;

        // A game the store knows nothing of is still listed in the end.
        Assert.Equal(["App 99", "Gamma"], Names().Order());
    }

    [Fact]
    public async Task AllGamesResultsStayThroughARefreshThatFindsOneIgnored()
    {
        test.Defaults = new();
        test.Found(2, 3, 4);
        test.Resumes(test.SignIn());
        await library.Open(test.Session);
        await library.Searching;
        ObservableCollection<IGameCard> cards = library.Page.Cards;
        test.Ignored.Add(3);

        await library.RefreshCommand.ExecuteAsync(null);

        Assert.Same(cards, library.Page.Cards);
        Assert.Equal(["Gamma", "Delta"], Names());
        Assert.Single(test.Store.Invocations, x => x.Method.Name == nameof(ISteamStore.Search));
    }

    [Fact]
    public async Task WhatIsReadIsSavedAndSoAreLaterChanges()
    {
        LibrarySnapshot? saved = null;
        test.Cache.Setup(x => x.Save(It.IsAny<LibrarySnapshot>(), It.IsAny<CancellationToken>()))
            .Callback((LibrarySnapshot snapshot, CancellationToken _) => saved = snapshot)
            .Returns(Task.CompletedTask);
        test.Wishlist.Add(3);
        test.Resumes(test.SignIn(Owned(1, "Alpha", 1)));

        await library.Open(test.Session);

        Assert.Equal("user", saved!.Account);
        Assert.Equal("CA", saved.Country);
        Assert.Equal([1u], saved.Games.Select(x => x.AppId));
        Assert.Equal([3u], saved.Lists!.Wishlist);
        Assert.Equal([1u, 3u], saved.Info.Select(x => x.AppId).Order());
        Assert.Equal(3, saved.Tags.Count);

        await library.Games[0].AppraiseCommand.ExecuteAsync(Appraisal.Hate);

        Assert.Equal([1u], saved.Lists!.Ignored);
    }

    [Fact]
    public async Task AFailedRefreshOrSaveIsNotAProblemForTheOther()
    {
        test.Library.Setup(x => x.Resume(test.Session, It.IsAny<IProgress<string>>(), It.IsAny<Action<SteamSignIn>>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new SteamLibraryException("Offline."));
        Cached(Snapshot(Owned(1, "Alpha", 1)));

        await library.Open(test.Session);

        Assert.Equal(["Alpha"], Names());
        Assert.Equal("Offline.", library.ErrorMessage);
        test.Cache.Verify(x => x.Save(It.IsAny<LibrarySnapshot>(), It.IsAny<CancellationToken>()), Times.Never);

        test.Cache.Setup(x => x.Save(It.IsAny<LibrarySnapshot>(), It.IsAny<CancellationToken>())).ThrowsAsync(new IOException("Disk full."));
        test.Resumes(test.SignIn(Owned(1, "Alpha", 1)));
        await library.RefreshCommand.ExecuteAsync(null);

        Assert.Null(library.ErrorMessage);
    }

    [Fact]
    public async Task TheListsAreSavedAsTheRefreshGoes()
    {
        test.Add(1, "Alpha");
        TaskCompletionSource<SteamSignIn> result = test.ResumesSlowly(test.SignIn(Owned(1, "Alpha", 1)));

        Task opening = library.Open(test.Session);

        // Once for the lists and once for the information, before the account's games have all been read.
        test.Cache.Verify(x => x.Save(It.Is<LibrarySnapshot>(saved => saved.Games.Count == 1 && saved.Lists != null), It.IsAny<CancellationToken>()), Times.Exactly(2));
        result.SetResult(test.SignIn(Owned(1, "Alpha", 1)));
        await opening;
        test.Cache.Verify(x => x.Save(It.IsAny<LibrarySnapshot>(), It.IsAny<CancellationToken>()), Times.Exactly(3));
    }

    [Fact]
    public async Task AStoreGameThatIsAppraisedIsSavedForTheNextStart()
    {
        List<LibrarySnapshot> saved = [];
        test.Cache.Setup(x => x.Save(It.IsAny<LibrarySnapshot>(), It.IsAny<CancellationToken>()))
            .Callback((LibrarySnapshot snapshot, CancellationToken _) => saved.Add(snapshot))
            .Returns(Task.CompletedTask);
        test.Defaults = new();
        test.Add(1, "Alpha");
        test.Add(2, "Beta");
        test.Found(2, 1, 2);
        test.Resumes(test.SignIn());
        await library.Open(test.Session);
        await library.Searching;
        Assert.Empty(saved[^1].Info);

        await library.Games[0].AppraiseCommand.ExecuteAsync(Appraisal.Like);
        Assert.Equal([library.Games[0].AppId], saved[^1].Info.Select(x => x.AppId));
    }

    [Fact]
    public async Task ClosingLetsGoOfTheDatabaseAndAbandonsARefresh()
    {
        test.ResumesSlowly();
        Task opening = library.Open(test.Session);

        test.Databases.Verify(x => x.Use("user"));
        test.Databases.Invocations.Clear();

        library.Close();
        await opening;

        test.Databases.Verify(x => x.Close());
        test.Cache.Verify(x => x.Save(It.IsAny<LibrarySnapshot>(), It.IsAny<CancellationToken>()), Times.Never);
        Assert.Empty(library.Games);
        Assert.Null(library.Status);
        Assert.Null(library.ErrorMessage);
    }

    [Fact]
    public async Task AnAbandonedRefreshThatFailsLeavesTheNextOneAlone()
    {
        TaskCompletionSource<SteamSignIn> first = new();
        test.Library.Setup(x => x.Resume(test.Session, It.IsAny<IProgress<string>>(), It.IsAny<Action<SteamSignIn>>(), It.IsAny<CancellationToken>()))
            .Returns(first.Task);
        Task abandoned = library.Open(test.Session);
        test.ResumesSlowly();
        Task current = library.Open(test.Session);

        first.SetException(new SteamLibraryException("Lost."));
        await abandoned;

        Assert.NotNull(library.Status);
        Assert.Null(library.ErrorMessage);
        library.Close();
        await current;
    }

    [Fact]
    public async Task OpeningAgainTheSameDayShowsWhatWasSavedAndOnlySignsInToTheStore()
    {
        Cached(Snapshot(Owned(1, "Alpha", 2)) with { Refreshed = At(-3) });

        await library.Open(test.Session);

        Assert.Equal(["Alpha"], Names());
        Assert.True(library.Games[0].TrackCommand.CanExecute(null));
        Assert.Null(library.Status);
        Assert.Null(library.ErrorMessage);
        test.Library.Verify(x => x.SignInToStore(test.Session, It.IsAny<CancellationToken>()), Times.Once);
        test.Library.Verify(x => x.Resume(It.IsAny<SteamSession>(), It.IsAny<IProgress<string>>(), It.IsAny<Action<SteamSignIn>>(), It.IsAny<CancellationToken>()), Times.Never);
        test.Account.Verify(x => x.GetLists(It.IsAny<WebSignIn>(), It.IsAny<CancellationToken>()), Times.Never);
        test.Store.Verify(x => x.GetTags(It.IsAny<CancellationToken>()), Times.Never);
        test.Store.Verify(x => x.GetGames(It.IsAny<IReadOnlyCollection<uint>>(), It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Theory]
    [InlineData(-13)]
    [InlineData(-200)]
    public async Task OpeningOnAnotherDayReadsFromSteamAndNotesWhen(int hours)
    {
        Cached(Snapshot(Owned(1, "Alpha", 2)) with { Refreshed = At(hours) });
        List<LibrarySnapshot> saved = Saved();
        test.Resumes(test.SignIn(Owned(1, "Alpha", 2)));

        await library.Open(test.Session);

        test.Library.Verify(x => x.SignInToStore(It.IsAny<SteamSession>(), It.IsAny<CancellationToken>()), Times.Never);
        Assert.Equal(test.Clock.Now, saved[^1].Refreshed);
    }

    [Fact]
    public async Task AskingToRefreshReadsFromSteamWhateverTheDay()
    {
        Cached(Snapshot(Owned(1, "Alpha", 2)) with { Refreshed = At(-1) });
        test.Resumes(test.SignIn(Owned(2, "Beta", 1)));
        await library.Open(test.Session);

        await library.RefreshCommand.ExecuteAsync(null);

        Assert.Equal(["Beta"], Names());
    }

    [Fact]
    public async Task ARefreshWithAProblemIsMadeAgainAtTheNextOpening()
    {
        Cached(Snapshot(Owned(1, "Alpha", 2)) with { Refreshed = At(-30) });
        List<LibrarySnapshot> saved = Saved();
        test.Resumes(test.SignIn(Owned(1, "Alpha", 2)) with { Problem = "Shared games are missing." });

        await library.Open(test.Session);

        Assert.All(saved, x => Assert.Equal(At(-30), x.Refreshed));
    }

    [Fact]
    public async Task AGameSavedWithoutANameIsAskedAboutThoughTheDayHasBeenRead()
    {
        Cached(Snapshot(Owned(1, "Alpha", 2)) with { Refreshed = At(-1) });
        test.Appraisals[4] = Appraisal.Like;

        await library.Open(test.Session);

        test.Store.Verify(x => x.GetGames(It.Is<IReadOnlyCollection<uint>>(ids => ids.SequenceEqual(new uint[] { 4 })), It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task ASessionSteamNoLongerAcceptsIsToldOfThoughTheDayHasBeenRead()
    {
        Cached(Snapshot(Owned(1, "Alpha", 2)) with { Refreshed = At(-1) });
        test.Library.Setup(x => x.SignInToStore(test.Session, It.IsAny<CancellationToken>()))
            .ThrowsAsync(new SteamLibraryException("Expired.", isSessionRejected: true));
        List<string> rejections = [];
        library.SessionRejected += rejections.Add;

        await library.Open(test.Session);

        Assert.Equal(["Expired."], rejections);
    }

    // Noon where the test runs, so that a few hours either way stay on the same day.
    private DateTimeOffset At(int hours)
    {
        DateTime noon = new(2026, 6, 15, 12, 0, 0, DateTimeKind.Unspecified);
        test.Clock.Now = new(noon, TimeZoneInfo.Local.GetUtcOffset(noon));
        return test.Clock.Now.AddHours(hours);
    }

    private List<LibrarySnapshot> Saved()
    {
        List<LibrarySnapshot> saved = [];
        test.Cache.Setup(x => x.Save(It.IsAny<LibrarySnapshot>(), It.IsAny<CancellationToken>()))
            .Callback((LibrarySnapshot snapshot, CancellationToken _) => saved.Add(snapshot))
            .Returns(Task.CompletedTask);
        return saved;
    }

    private void Cached(LibrarySnapshot snapshot)
        => test.Cache.Setup(x => x.Load("user", It.IsAny<CancellationToken>())).ReturnsAsync(snapshot);

    private LibrarySnapshot Snapshot(params OwnedGame[] games)
        => new()
        {
            Account = "user",
            Games = games,
            Lists = new() { Wishlist = [], Ignored = [] },
            Info = [new() { AppId = 1, Name = "Alpha", TagIds = [1] }, new() { AppId = 3, Name = "Gamma", ReviewPercent = 99, ReviewCount = 5000 }],
            Tags = [new() { Id = 1, Name = "Action" }]
        };

    private IEnumerable<string> Names()
        => library.Games.Select(x => x.Name);

    private OwnedGame Owned(uint appId, string name, int day)
        => new() { AppId = appId, Name = name, LastPlayed = new DateTimeOffset(2026, 1, day, 12, 0, 0, TimeSpan.Zero) };
}
