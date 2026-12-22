namespace Markwardt.SteamCurator.Tests;

public sealed class RecommendationsTests
{
    private readonly TestLibrary test = new();
    private readonly LibraryViewModel library;
    private readonly IRecommendations recommendations;

    public RecommendationsTests()
    {
        test.Add(1, "Seed", tags: 1);
        test.Add(2, "Ignored one", tags: 1);
        test.Add(3, "Disliked one", tags: 1);
        test.Add(4, "Owned one", tags: 1);
        for (uint appId = 100; appId < 130; appId++)
        {
            test.Add(appId, $"Suggestion {appId}", tags: appId % 2 == 0 ? [1] : [1, 2]);
        }

        test.Add(200, "Like added", tags: 1);
        test.Add(201, "Also like added", tags: 1);
        test.Add(210, "Tracked seed", tags: 1);
        test.Add(211, "Found from tracked", tags: 1);
        test.Appraisals[1] = Appraisal.Favorite;
        test.Appraisals[3] = Appraisal.Dislike;
        test.Ignored.Add(2);
        test.Similar[1] = [2, 3, 4, .. Enumerable.Range(100, 30).Select(x => (uint)x)];
        test.Similar[4] = [200, 201];
        library = test.Create();
        recommendations = library.Recommendations;
    }

    [Fact]
    public async Task ShowsUnappraisedGamesAFewRowsAtATimeWithEverythingACardNeeds()
    {
        await Open();
        await library.Page.Loading;

        // The library's own card has had its pictures by now.
        test.Images.Invocations.Clear();

        await recommendations.FindCommand.ExecuteAsync(null);
        await recommendations.Page.Loading;

        Assert.Equal(24, recommendations.Page.Cards.Count);
        IGameCard first = recommendations.Page.Cards[0];
        Assert.Equal("Owned one", first.Entry.Name);
        Assert.True(first.Entry.IsOwned);
        Assert.Equal("About Owned one", first.Description);
        Assert.Equal("Action", first.Entry.TagsText);
        Assert.Equal("Similar to Seed", first.Note);
        Assert.DoesNotContain(recommendations.Page.Cards, x => x.Entry.AppId is 1 or 2 or 3);
        Assert.False(recommendations.IsSearching);
        Assert.Empty(recommendations.Message);
        test.Images.Verify(x => x.Load("header", It.IsAny<CancellationToken>()), Times.Exactly(24));
        test.Images.Verify(x => x.LoadThumbnail(It.IsAny<string>(), 240, It.IsAny<CancellationToken>()), Times.Exactly(24 * 3));

        uint[] shown = recommendations.Page.Cards.Select(x => x.Entry.AppId).ToArray();
        recommendations.Page.Rows.ReachEnd();

        Assert.Equal(31, recommendations.Page.Cards.Count);
        Assert.Equal(shown, recommendations.Page.Cards.Take(24).Select(x => x.Entry.AppId));
        recommendations.Page.Rows.ReachEnd();
        Assert.Equal(31, recommendations.Page.Cards.Count);

        recommendations.Page.Rows.Fit(3);
        Assert.Equal(31, recommendations.Page.Cards.Count);
    }

    [Fact]
    public async Task TheLibrarysStatusSaysWhatASearchIsDoing()
    {
        await Open();
        List<string?> statuses = [];
        library.PropertyChanged += (_, args) =>
        {
            if (args.PropertyName == nameof(library.Status))
            {
                statuses.Add(library.Status);
            }
        };

        await recommendations.FindCommand.ExecuteAsync(null);

        Assert.Contains("Reading your appraisals...", statuses);
        Assert.Null(statuses[^1]);
        Assert.Null(library.Status);
    }

    [Fact]
    public async Task HasFiltersOfItsOwnThatStartClearedAndNotesWhenTheyChange()
    {
        await Open();
        library.Tags.Choices.Single(x => x.Name == "Puzzle").ExcludeCommand.Execute(null);
        library.NameFilter = "nothing is called this";
        library.ShowCommand.Execute(GameList.Recommended);

        Assert.Equal(["Action", "Horror", "Puzzle"], recommendations.Filters.Tags.Choices.Select(x => x.Name));
        Assert.Equal(0, library.ChosenFilterCount);

        // None of what filters the lists applies here.
        await recommendations.FindCommand.ExecuteAsync(null);
        recommendations.Page.Rows.ReachEnd();
        Assert.Equal(31, recommendations.Page.Cards.Count);
        Assert.False(recommendations.IsStale);

        recommendations.Filters.Tags.Choices.Single(x => x.Name == "Puzzle").ExcludeCommand.Execute(null);

        Assert.True(recommendations.IsStale);
        Assert.Equal(1, library.ChosenFilterCount);
        Assert.True(library.HasChosenFilters);

        await recommendations.FindCommand.ExecuteAsync(null);

        Assert.False(recommendations.IsStale);
        Assert.Equal(16, recommendations.Page.Cards.Count);
        Assert.All(recommendations.Page.Cards, x => Assert.Equal("Action", x.Entry.TagsText));

        // The lists keep their own, and these are as they were left on coming back.
        library.ShowCommand.Execute(GameList.All);
        Assert.Equal(2, library.ChosenFilterCount);
        library.ShowCommand.Execute(GameList.Recommended);
        Assert.Equal(1, library.ChosenFilterCount);
        Assert.False(recommendations.IsStale);

        library.Close();

        Assert.Equal(0, recommendations.Filters.ChosenCount);
        Assert.False(recommendations.IsStale);
    }

    [Fact]
    public async Task TheRatingReviewCountReleaseAndPriceFiltersNarrowTheSuggestionsAndAreCounted()
    {
        await Open();
        library.ShowCommand.Execute(GameList.Recommended);
        await recommendations.FindCommand.ExecuteAsync(null);
        recommendations.Page.Rows.ReachEnd();
        int all = recommendations.Page.Cards.Count;
        Assert.False(recommendations.IsStale);

        recommendations.Filters.ReviewCount.MinimumText = "10k";

        Assert.True(recommendations.IsStale);
        Assert.Equal(1, library.ChosenFilterCount);

        await recommendations.FindCommand.ExecuteAsync(null);

        Assert.Empty(recommendations.Page.Cards);
        Assert.Equal("No similar games pass these filters.", recommendations.Message);

        recommendations.Filters.ReviewCount.MinimumText = string.Empty;
        recommendations.Filters.Rating.MinimumText = "10";
        recommendations.Filters.Price.MaximumText = "100";
        library.ShowCommand.Execute(GameList.All);
        Assert.Equal(0, library.ChosenFilterCount);
        library.ShowCommand.Execute(GameList.Recommended);
        Assert.Equal(2, library.ChosenFilterCount);

        library.Close();

        Assert.Equal(0, recommendations.Filters.ChosenCount);
        Assert.True(all > 0);
    }

    [Fact]
    public async Task TheDiscountFilterKeepsOnlySuggestionsOnSaleAtLeastThatMuchOff()
    {
        test.Discount(100, 50);
        test.Discount(101, 30);
        await Open();
        library.ShowCommand.Execute(GameList.Recommended);

        recommendations.Filters.Discount.MinimumText = "40";
        await recommendations.FindCommand.ExecuteAsync(null);

        Assert.Equal(["Suggestion 100"], recommendations.Page.Cards.Select(x => x.Entry.Name));
        Assert.Equal(1, library.ChosenFilterCount);
    }

    [Fact]
    public async Task ClearingForgetsTheSuggestionsButKeepsTheFiltersSeedsAndPins()
    {
        await Open();
        library.ShowCommand.Execute(GameList.Recommended);
        Assert.False(recommendations.HasSearched);
        recommendations.Filters.Tags.Choices.Single(x => x.Name == "Puzzle").ExcludeCommand.Execute(null);
        recommendations.Seeds.Counts[0].DecreaseCommand.Execute(null);
        recommendations.Taste.Search = "horror";
        recommendations.Taste.Matches[0].LikeCommand.Execute(null);
        await recommendations.FindCommand.ExecuteAsync(null);
        Assert.True(recommendations.HasSearched);
        Assert.NotEmpty(recommendations.Page.Cards);
        recommendations.Filters.Tags.Choices.Single(x => x.Name == "Horror").ExcludeCommand.Execute(null);
        Assert.True(recommendations.IsStale);

        recommendations.ClearCommand.Execute(null);

        Assert.False(recommendations.HasSearched);
        Assert.Empty(recommendations.Page.Cards);
        Assert.Empty(recommendations.Message);
        Assert.Null(recommendations.ErrorMessage);
        Assert.False(recommendations.IsStale);
        Assert.Equal(2, recommendations.Filters.ChosenCount);
        Assert.False(recommendations.Seeds.IsDefault);
        Assert.Equal(new Dictionary<int, bool> { [3] = true }, recommendations.Taste.Pins);

        recommendations.Filters.Tags.Choices.Single(x => x.Name == "Horror").ExcludeCommand.Execute(null);
        Assert.False(recommendations.IsStale);

        await recommendations.FindCommand.ExecuteAsync(null);
        Assert.True(recommendations.HasSearched);
        Assert.NotEmpty(recommendations.Page.Cards);
    }

    [Fact]
    public async Task ClearingWhileSearchingAbandonsTheSearch()
    {
        await Open();
        library.ShowCommand.Execute(GameList.Recommended);
        TaskCompletionSource<IReadOnlyList<StoreGame>> blocked = new();
        test.Store.Setup(x => x.GetSimilar(1, It.IsAny<IReadOnlyCollection<int>>(), It.IsAny<IReadOnlyCollection<int>>(), It.IsAny<int>(), It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .Returns((uint _, IReadOnlyCollection<int> _, IReadOnlyCollection<int> _, int _, string _, CancellationToken cancellation) => blocked.Task.WaitAsync(cancellation));

        Task finding = recommendations.FindCommand.ExecuteAsync(null);
        Assert.True(recommendations.IsSearching);

        recommendations.ClearCommand.Execute(null);
        await finding;

        Assert.False(recommendations.IsSearching);
        Assert.False(recommendations.HasSearched);
        Assert.Empty(recommendations.Status);
        Assert.Empty(recommendations.Page.Cards);
    }

    [Fact]
    public async Task HasSeedsThatStartAtTheDefaultAndNoteWhenTheyChange()
    {
        await Open();
        library.ShowCommand.Execute(GameList.Recommended);
        IRecommendationSeeds seeds = recommendations.Seeds;

        Assert.True(seeds.IsDefault);
        seeds.Counts[0].DecreaseCommand.Execute(null);
        Assert.False(recommendations.IsStale);

        await recommendations.FindCommand.ExecuteAsync(null);
        seeds.Counts[0].IncreaseCommand.Execute(null);

        Assert.True(recommendations.IsStale);
        Assert.True(seeds.IsDefault);
        Assert.Equal(0, library.ChosenFilterCount);

        await recommendations.FindCommand.ExecuteAsync(null);
        Assert.False(recommendations.IsStale);

        seeds.Counts[1].DecreaseCommand.Execute(null);
        Assert.True(recommendations.IsStale);
        await recommendations.FindCommand.ExecuteAsync(null);

        seeds.ResetCommand.Execute(null);
        Assert.True(recommendations.IsStale);
        Assert.True(seeds.IsDefault);

        seeds.Counts[2].Set(1);
        library.Close();

        Assert.True(seeds.IsDefault);
        Assert.False(recommendations.IsStale);
    }

    [Fact]
    public async Task AnAddedGameIsSearchedFromAlongsideTheAppraisedOnes()
    {
        await Open();
        recommendations.Seeds.Search = "owned";
        ISeedMatch match = Assert.Single(recommendations.Seeds.Matches);
        Assert.Equal("Owned one", match.Name);

        match.AddCommand.Execute(null);
        await recommendations.FindCommand.ExecuteAsync(null);
        recommendations.Page.Rows.ReachEnd();

        IGameCard liked = recommendations.Page.Cards.Single(x => x.Entry.AppId == 200);
        Assert.Equal("Similar to Owned one", liked.Note);
        Assert.Contains(recommendations.Page.Cards, x => x.Entry.AppId == 201);
        Assert.Equal("Similar to Seed", recommendations.Page.Cards.First(x => x.Entry.AppId == 100).Note);
        Assert.DoesNotContain(recommendations.Page.Cards, x => x.Entry.AppId == 4);
    }

    [Fact]
    public async Task ARemovedGameIsNotDrawnFrom()
    {
        await Open();
        recommendations.Seeds.Search = "seed";
        await recommendations.FindCommand.ExecuteAsync(null);
        recommendations.Seeds.Search = "seed";
        ISeedMatch match = Assert.Single(recommendations.Seeds.Matches);

        match.RemoveCommand.Execute(null);
        await recommendations.FindCommand.ExecuteAsync(null);

        Assert.Empty(recommendations.Page.Cards);
        Assert.Equal("These seeds leave no game to draw from. Raise a count or add a game under Seeds.", recommendations.Message);
        test.Store.Verify(x => x.GetSimilar(1, It.IsAny<IReadOnlyCollection<int>>(), It.IsAny<IReadOnlyCollection<int>>(), It.IsAny<int>(), It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Once);

        recommendations.Seeds.ResetCommand.Execute(null);
        await recommendations.FindCommand.ExecuteAsync(null);

        Assert.NotEmpty(recommendations.Page.Cards);
        Assert.Empty(recommendations.Message);
    }

    [Fact]
    public async Task CountsOfNoneDrawNothing()
    {
        await Open();
        recommendations.Seeds.Counts[0].Set(0);
        recommendations.Seeds.Counts[1].Set(0);
        recommendations.Seeds.Counts[2].Set(0);

        await recommendations.FindCommand.ExecuteAsync(null);

        Assert.Empty(recommendations.Page.Cards);
        Assert.Equal("These seeds leave no game to draw from. Raise a count or add a game under Seeds.", recommendations.Message);
    }

    [Fact]
    public async Task OnlyGamesTheAppKnowsTheNameOfAreFoundToAdd()
    {
        await Open();

        recommendations.Seeds.Search = "OWNED";
        Assert.Equal(["Owned one"], recommendations.Seeds.Matches.Select(x => x.Name));

        recommendations.Seeds.Search = "suggestion 10";
        Assert.Empty(recommendations.Seeds.Matches);

        await recommendations.FindCommand.ExecuteAsync(null);
        string suggested = recommendations.Page.Cards.Select(x => x.Entry.Name).First(x => x.StartsWith("Suggestion"));
        recommendations.Seeds.Search = suggested.ToUpperInvariant();

        Assert.Equal([suggested], recommendations.Seeds.Matches.Select(x => x.Name));

        recommendations.Seeds.Search = "e";
        Assert.Equal(8, recommendations.Seeds.Matches.Count);
        Assert.Equal(recommendations.Seeds.Matches.Select(x => x.Name).Order(StringComparer.CurrentCultureIgnoreCase).OrderByDescending(x => x.StartsWith('e')).ToList(),
            recommendations.Seeds.Matches.Select(x => x.Name));
    }

    [Fact]
    public async Task TrackedGamesAreDrawnFromWhenTooFewAreAppraisedAndAreNotSuggested()
    {
        test.Tracked[210] = Tracking.Priority;
        test.Similar[210] = [211, 210];
        await Open();

        await recommendations.FindCommand.ExecuteAsync(null);
        recommendations.Page.Rows.ReachEnd();

        IGameCard found = recommendations.Page.Cards.Single(x => x.Entry.AppId == 211);
        Assert.Equal("Similar to Tracked seed", found.Note);
        Assert.DoesNotContain(recommendations.Page.Cards, x => x.Entry.AppId == 210);
        test.Store.Verify(x => x.GetSimilar(210, It.IsAny<IReadOnlyCollection<int>>(), It.IsAny<IReadOnlyCollection<int>>(), It.IsAny<int>(), It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task SaysWhenNoAppraisedGamePassesTheFilters()
    {
        await Open();
        recommendations.Filters.Tags.Choices.Single(x => x.Name == "Action").ExcludeCommand.Execute(null);

        await recommendations.FindCommand.ExecuteAsync(null);

        Assert.Equal("No game appraised Like or higher, and no tracked game, passes these filters.", recommendations.Message);
        Assert.Empty(recommendations.Page.Cards);
    }

    [Fact]
    public async Task ACardCanBeAppraisedAndIsNotSuggestedAgain()
    {
        await Open();
        await recommendations.FindCommand.ExecuteAsync(null);
        IGameEntry first = recommendations.Page.Cards[0].Entry;

        await first.AppraiseCommand.ExecuteAsync(Appraisal.Dislike);
        Assert.Equal(24, recommendations.Page.Cards.Count);

        await recommendations.FindCommand.ExecuteAsync(null);
        Assert.DoesNotContain(recommendations.Page.Cards, x => x.Entry == first);
    }

    [Fact]
    public async Task GamesIgnoredSinceTheSearchAreNotAmongThoseLoadedLater()
    {
        await Open();
        await recommendations.FindCommand.ExecuteAsync(null);
        test.Found(1, 129);

        // Searching anew finds the game that is then ignored.
        library.Show(GameOwnership.Owned);
        library.Show(GameOwnership.None);
        await library.Searching;
        await library.Games.Single().AppraiseCommand.ExecuteAsync(Appraisal.Hate);

        recommendations.Page.Rows.ReachEnd();

        Assert.Equal(30, recommendations.Page.Cards.Count);
        Assert.DoesNotContain(recommendations.Page.Cards, x => x.Entry.AppId == 129);
    }

    [Fact]
    public async Task GamesOnTheWishlistAreNotSuggested()
    {
        test.Wishlist.Add(100);
        await Open();

        await recommendations.FindCommand.ExecuteAsync(null);
        recommendations.Page.Rows.ReachEnd();

        Assert.Equal(30, recommendations.Page.Cards.Count);
        Assert.DoesNotContain(recommendations.Page.Cards, x => x.Entry.AppId == 100);
    }

    [Fact]
    public async Task DismissedGamesAreNotSuggestedWhetherOrNotSteamIgnoresThem()
    {
        test.Dismissed.Add(100);
        await Open();

        await recommendations.FindCommand.ExecuteAsync(null);
        recommendations.Page.Rows.ReachEnd();

        Assert.Equal(30, recommendations.Page.Cards.Count);
        Assert.DoesNotContain(recommendations.Page.Cards, x => x.Entry.AppId == 100);
    }

    [Fact]
    public async Task AGameFoundOnlyByTheTagsTheUserLikesSaysSo()
    {
        test.Add(1, "Seed", tags: [1, 2]);
        test.Add(5, "Another seed", tags: [1, 2]);
        test.Add(150, "By tags", tags: [1, 2]);
        test.Appraisals[5] = Appraisal.Favorite;
        test.Found(1, 150);
        await Open();

        await recommendations.FindCommand.ExecuteAsync(null);
        recommendations.Page.Rows.ReachEnd();

        IGameCard found = recommendations.Page.Cards.Single(x => x.Entry.AppId == 150);
        Assert.Equal("Has tags you like", found.Note);
        Assert.Equal("Similar to Seed", recommendations.Page.Cards.Single(x => x.Entry.AppId == 101).Note.Split(" and ")[0]);
    }

    [Fact]
    public async Task TrackedGamesAreNotSuggested()
    {
        test.Tracked[100] = Tracking.Backburner;
        await Open();

        await recommendations.FindCommand.ExecuteAsync(null);
        recommendations.Page.Rows.ReachEnd();

        Assert.Equal(30, recommendations.Page.Cards.Count);
        Assert.DoesNotContain(recommendations.Page.Cards, x => x.Entry.AppId == 100);
    }

    [Fact]
    public async Task GamesTrackedSinceTheSearchAreNotAmongThoseLoadedLater()
    {
        await Open();
        await recommendations.FindCommand.ExecuteAsync(null);
        Assert.DoesNotContain(recommendations.Page.Cards, x => x.Entry.AppId == 129);

        await ((IRecommendationHost)library).Entry(129).TrackCommand.ExecuteAsync(Tracking.Backburner);
        recommendations.Page.Rows.ReachEnd();

        Assert.Equal(30, recommendations.Page.Cards.Count);
        Assert.DoesNotContain(recommendations.Page.Cards, x => x.Entry.AppId == 129);
    }

    [Fact]
    public async Task ReadsMissingInformationAboutAppraisedGamesBeforeFilteringThem()
    {
        test.Store.SetupSequence(x => x.GetGames(It.Is<IReadOnlyCollection<uint>>(ids => ids.Count > 0), It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new SteamStoreException("Busy."))
            .ReturnsAsync([new StoreGame { AppId = 1, Name = "Seed", TagIds = [1] }]);
        test.Appraisals.Remove(3);
        test.Ignored.Clear();
        await Open();
        recommendations.Filters.Tags.Choices.Single(x => x.Name == "Action").IncludeCommand.Execute(null);

        await recommendations.FindCommand.ExecuteAsync(null);

        Assert.NotEmpty(recommendations.Page.Cards);
    }

    [Fact]
    public async Task SuggestionsShowEvenWhenTheirPicturesCannotBeReadAndThoseCanBeRetried()
    {
        await Open();
        library.ShowCommand.Execute(GameList.Recommended);
        test.Store.Setup(x => x.GetCards(It.IsAny<IReadOnlyCollection<uint>>(), It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new SteamStoreException("Busy."));

        await recommendations.FindCommand.ExecuteAsync(null);

        Assert.Equal("Busy.", recommendations.Page.ErrorMessage);
        Assert.Equal("Owned one", recommendations.Page.Cards[0].Entry.Name);
        Assert.Empty(recommendations.Page.Cards[0].Description);
        Assert.False(recommendations.IsSearching);

        test.Store.Setup(x => x.GetCards(It.IsAny<IReadOnlyCollection<uint>>(), It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync([new StoreGameDetails { Game = new() { AppId = 4, Name = "Owned one" }, ShortDescription = "Read" }]);
        recommendations.Page.RetryCommand.Execute(null);

        Assert.Null(recommendations.Page.ErrorMessage);
        Assert.Equal("Read", recommendations.Page.Cards[0].Description);
    }

    [Fact]
    public async Task ClosingTheLibraryForgetsTheSuggestions()
    {
        await Open();
        await recommendations.FindCommand.ExecuteAsync(null);

        library.Close();

        Assert.Empty(recommendations.Page.Cards);
        Assert.Empty(recommendations.Message);
        Assert.False(recommendations.FindCommand.CanExecute(null));
    }

    [Fact]
    public async Task ACardWithoutASummaryShowsTheStartOfTheFullDescription()
    {
        StoreGameDetails details = new() { Game = new() { AppId = 1, Name = "Old" }, Description = "First line\nSecond line" };
        GameCard card = new(Mock.Of<IGameEntry>(), string.Empty, Mock.Of<IImageLoader>());

        await card.Describe(details);

        Assert.Equal("First line Second line", card.Description);
    }

    [Fact]
    public async Task AReleasedCardAbandonsItsDownloads()
    {
        Mock<IImageLoader> images = new();
        List<CancellationToken> downloads = [];
        images.Setup(x => x.Load("header", It.IsAny<CancellationToken>()))
            .Returns(async (string _, CancellationToken cancellation) =>
            {
                downloads.Add(cancellation);
                await Task.Delay(Timeout.Infinite, cancellation);
                return null;
            });
        GameCard card = new(Mock.Of<IGameEntry>(), string.Empty, images.Object);
        Task describing = card.Describe(new() { Game = new() { AppId = 1, Name = "Old" }, HeaderUrl = "header", ShortDescription = "About" });

        card.Release();
        await describing;

        Assert.True(Assert.Single(downloads).IsCancellationRequested);
        Assert.Empty(card.Description);
        Assert.True(card.IsLoading);
    }

    [Fact]
    public async Task HasATasteThatNamesTagsPinsThemAndNotesWhenTheyChange()
    {
        await Open();
        library.ShowCommand.Execute(GameList.Recommended);
        IRecommendationTaste taste = recommendations.Taste;

        taste.Search = "puz";
        taste.Matches[0].LikeCommand.Execute(null);

        Assert.False(recommendations.IsStale);
        Assert.Equal("1 Liked", taste.Summary);

        await recommendations.FindCommand.ExecuteAsync(null);
        taste.Matches[0].DislikeCommand.Execute(null);

        Assert.True(recommendations.IsStale);
        Assert.Equal("1 Disliked", taste.Summary);
        Assert.Equal(0, library.ChosenFilterCount);

        await recommendations.FindCommand.ExecuteAsync(null);
        Assert.False(recommendations.IsStale);

        taste.ResetCommand.Execute(null);
        Assert.True(recommendations.IsStale);
        Assert.False(taste.HasPinned);
    }

    [Fact]
    public async Task FindingLearnsWhatTheGamesLeanTowardAndClosingTheLibraryForgetsItAndThePins()
    {
        await Open();
        library.ShowCommand.Execute(GameList.Recommended);
        IRecommendationTaste taste = recommendations.Taste;
        Assert.False(taste.HasLearned);
        taste.Search = "horror";
        taste.Matches[0].LikeCommand.Execute(null);

        await recommendations.FindCommand.ExecuteAsync(null);

        Assert.True(taste.HasLearned);
        Assert.Contains(taste.Liked, x => x is { Name: "Horror", IsPinned: true });
        Assert.False(recommendations.IsStale);

        library.Close();

        Assert.False(taste.HasLearned);
        Assert.False(taste.HasPinned);
        Assert.Empty(taste.Search);
        Assert.False(recommendations.IsStale);
    }

    // On the dispatcher, as in the app, where the describing that runs at once never does so on two threads.
    [AvaloniaFact]
    public async Task SuggestionsAreShownAtOnceAndReorderedByDescriptorsOnlyWhenAskedTo()
    {
        TaskCompletionSource<bool> answers = new();
        test.Described = new()
        {
            Tree = new DescriptorTree().Apply([new() { Kind = TreeChangeKind.Add, Name = "Ghosts", Definition = "Has ghosts." }]).Tree,
            Settings = new() { IsAllowed = true }
        };
        test.Describer.Setup(x => x.Describe(It.IsAny<PromptProvider>(), It.IsAny<IReadOnlyList<Descriptor>>(), It.IsAny<IReadOnlyList<GameDossier>>(), It.IsAny<CancellationToken>()))
            .Returns(async (PromptProvider _, IReadOnlyList<Descriptor> asked, IReadOnlyList<GameDossier> games, CancellationToken _) =>
            {
                await answers.Task;
                return games.Select(game => new GameReading
                {
                    AppId = game.Game.AppId,
                    Levels = asked.ToDictionary(x => x.Id, _ => game.Game.AppId is 1 or 129 ? DescriptorLevel.Core : DescriptorLevel.Absent)
                }).ToList();
            });
        await Open();
        library.ShowCommand.Execute(GameList.Recommended);

        await recommendations.FindCommand.ExecuteAsync(null);

        Assert.True(recommendations.IsDescribing);
        Assert.StartsWith("Describing 0 of ", recommendations.DescribingText, StringComparison.Ordinal);
        Assert.Equal(recommendations.DescribingText, library.Status);
        Assert.Equal((true, recommendations.DescribingCount, 0), (library.IsStatusBusy, library.StatusTotal, library.StatusDone));
        library.ShowCommand.Execute(GameList.All);
        Assert.StartsWith("Describing ", library.Status, StringComparison.Ordinal);
        Assert.EndsWith(" waiting...", library.Status, StringComparison.Ordinal);
        Assert.Equal(0, library.StatusTotal);
        library.ShowCommand.Execute(GameList.Recommended);
        Assert.False(recommendations.CanUpdateOrder);
        uint first = recommendations.Page.Cards[0].Entry.AppId;
        Assert.NotEqual(129u, first);

        answers.SetResult(true);
        await Task.Delay(TimeSpan.FromMilliseconds(100), TestContext.Current.CancellationToken);

        Assert.False(recommendations.IsDescribing);
        Assert.True(recommendations.CanUpdateOrder);
        Assert.Equal(first, recommendations.Page.Cards[0].Entry.AppId);

        recommendations.UpdateOrderCommand.Execute(null);

        Assert.Equal(129u, recommendations.Page.Cards[0].Entry.AppId);
        Assert.False(recommendations.CanUpdateOrder);
    }

    private Task Open()
    {
        test.Resumes(test.SignIn(new OwnedGame { AppId = 4, Name = "Owned one" }));
        return library.Open(test.Session);
    }
}
