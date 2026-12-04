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

        test.Appraisals[1] = Appraisal.Favorite;
        test.Appraisals[3] = Appraisal.Dislike;
        test.Ignored.Add(2);
        test.Similar[1] = [2, 3, 4, .. Enumerable.Range(100, 30).Select(x => (uint)x)];
        library = test.Create();
        recommendations = library.Recommendations;
    }

    [Fact]
    public async Task ShowsUnappraisedGamesInPagesWithEverythingACardNeeds()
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
        Assert.Equal("31 suggestions", recommendations.Summary);
        Assert.Equal("Page 1 of 2", recommendations.Pager.Text);
        Assert.False(recommendations.IsSearching);
        Assert.Empty(recommendations.Message);
        test.Images.Verify(x => x.Load("header", It.IsAny<CancellationToken>()), Times.Exactly(24));
        test.Images.Verify(x => x.LoadThumbnail(It.IsAny<string>(), 240, It.IsAny<CancellationToken>()), Times.Exactly(24 * 3));

        uint[] shown = recommendations.Page.Cards.Select(x => x.Entry.AppId).ToArray();
        recommendations.Pager.NextCommand.Execute(null);

        Assert.Equal(7, recommendations.Page.Cards.Count);
        Assert.Empty(recommendations.Page.Cards.Select(x => x.Entry.AppId).Intersect(shown));
        Assert.False(recommendations.Pager.NextCommand.CanExecute(null));

        recommendations.Pager.PreviousCommand.Execute(null);
        Assert.Equal(shown, recommendations.Page.Cards.Select(x => x.Entry.AppId));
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
    public async Task IncludedCustomTagsChooseWhatIsComparedAndExcludedOnesHideSuggestionsToo()
    {
        test.Tag(1, "Cozy", 1);
        test.Tag(2, "Seen", 100);
        await Open();
        library.CustomTags.Choices.Single(x => x.Choice.Name == "Cozy").Choice.IncludeCommand.Execute(null);
        library.CustomTags.Choices.Single(x => x.Choice.Name == "Seen").Choice.ExcludeCommand.Execute(null);

        await recommendations.FindCommand.ExecuteAsync(null);

        Assert.Equal("30 suggestions", recommendations.Summary);
        Assert.DoesNotContain(recommendations.Page.Cards, x => x.Entry.AppId == 100);

        library.CustomTags.Choices.Single(x => x.Choice.Name == "Cozy").Choice.ExcludeCommand.Execute(null);
        await recommendations.FindCommand.ExecuteAsync(null);

        Assert.Equal("No game appraised Like or higher passes these filters.", recommendations.Message);
    }

    [Fact]
    public async Task UsesTheSameFiltersAsTheListsAndNotesWhenTheyChange()
    {
        await Open();
        library.Tags.Choices.Single(x => x.Name == "Puzzle").ExcludeCommand.Execute(null);
        library.NameFilter = "suggestion";
        Assert.False(recommendations.IsStale);

        // The appraised seed has to pass the filters as well.
        await recommendations.FindCommand.ExecuteAsync(null);
        Assert.Contains("No game appraised", recommendations.Message);

        library.NameFilter = string.Empty;
        Assert.True(recommendations.IsStale);
        await recommendations.FindCommand.ExecuteAsync(null);

        Assert.False(recommendations.IsStale);
        Assert.Equal(16, recommendations.Page.Cards.Count);
        Assert.All(recommendations.Page.Cards, x => Assert.Equal("Action", x.Entry.TagsText));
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
    public async Task GamesIgnoredSinceTheSearchAreNotOnLaterPages()
    {
        await Open();
        await recommendations.FindCommand.ExecuteAsync(null);
        test.Found(1, 128);

        // Searching anew finds the game that is then ignored.
        library.Show(GameOwnership.Owned);
        library.Show(GameOwnership.None);
        await library.Searching;
        await library.Games.Single().AppraiseCommand.ExecuteAsync(Appraisal.Hate);

        recommendations.Pager.NextCommand.Execute(null);

        Assert.Equal(6, recommendations.Page.Cards.Count);
        Assert.DoesNotContain(recommendations.Page.Cards, x => x.Entry.AppId == 128);
        Assert.False(recommendations.Pager.NextCommand.CanExecute(null));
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
        library.Tags.Choices.Single(x => x.Name == "Action").IncludeCommand.Execute(null);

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
        Assert.Empty(recommendations.Summary);
        Assert.False(recommendations.Pager.IsNeeded);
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

    private Task Open()
    {
        test.Resumes(test.SignIn(new OwnedGame { AppId = 4, Name = "Owned one" }));
        return library.Open(test.Session);
    }
}
