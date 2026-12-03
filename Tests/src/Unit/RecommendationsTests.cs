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

        await recommendations.FindCommand.ExecuteAsync(null);
        await recommendations.LoadingPictures;

        Assert.Equal(24, recommendations.Cards.Count);
        IRecommendationCard first = recommendations.Cards[0];
        Assert.Equal("Owned one", first.Entry.Name);
        Assert.True(first.Entry.IsOwned);
        Assert.Equal("About Owned one", first.Description);
        Assert.Equal("Action", first.TagsText);
        Assert.Equal("Similar to Seed", first.SimilarText);
        Assert.DoesNotContain(recommendations.Cards, x => x.Entry.AppId is 1 or 2 or 3);
        Assert.Equal("24 shown of 31 suggestions", recommendations.Summary);
        Assert.False(recommendations.IsSearching);
        Assert.Empty(recommendations.Message);
        test.Images.Verify(x => x.Load("header", It.IsAny<CancellationToken>()), Times.Exactly(24));
        test.Images.Verify(x => x.LoadThumbnail(It.IsAny<string>(), 240, It.IsAny<CancellationToken>()), Times.Exactly(24 * 3));

        await recommendations.LoadMoreCommand.ExecuteAsync(null);

        Assert.Equal(31, recommendations.Cards.Count);
        Assert.Equal(31, recommendations.Cards.Select(x => x.Entry.AppId).Distinct().Count());
        Assert.False(recommendations.CanLoadMore);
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
        Assert.Contains("No game you appraised", recommendations.Message);

        library.NameFilter = string.Empty;
        Assert.True(recommendations.IsStale);
        await recommendations.FindCommand.ExecuteAsync(null);

        Assert.False(recommendations.IsStale);
        Assert.Equal(16, recommendations.Cards.Count);
        Assert.All(recommendations.Cards, x => Assert.Equal("Action", x.TagsText));
    }

    [Fact]
    public async Task ACardCanBeAppraisedAndIsNotSuggestedAgain()
    {
        await Open();
        await recommendations.FindCommand.ExecuteAsync(null);
        IGameEntry first = recommendations.Cards[0].Entry;

        await first.AppraiseCommand.ExecuteAsync(Appraisal.Dislike);
        Assert.Equal(24, recommendations.Cards.Count);

        await recommendations.FindCommand.ExecuteAsync(null);
        Assert.DoesNotContain(recommendations.Cards, x => x.Entry == first);
    }

    [Fact]
    public async Task GamesIgnoredSinceTheSearchAreNotAddedByLoadingMore()
    {
        await Open();
        await recommendations.FindCommand.ExecuteAsync(null);
        library.ShowCommand.Execute(GameList.All);
        test.Found(1, 128);
        library.ShowCommand.Execute(GameList.Owned);
        library.ShowCommand.Execute(GameList.All);
        await library.Searching;
        await library.Games.Single().ToggleIgnoreCommand.ExecuteAsync(null);

        await recommendations.LoadMoreCommand.ExecuteAsync(null);

        Assert.Equal(30, recommendations.Cards.Count);
        Assert.DoesNotContain(recommendations.Cards, x => x.Entry.AppId == 128);
        Assert.False(recommendations.CanLoadMore);
    }

    [Fact]
    public async Task ReadsMissingInformationAboutAppraisedGamesBeforeFilteringThem()
    {
        test.Store.SetupSequence(x => x.GetGames(It.IsAny<IReadOnlyCollection<uint>>(), It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new SteamStoreException("Busy."))
            .ReturnsAsync([new StoreGame { AppId = 1, Name = "Seed", TagIds = [1] }]);
        test.Appraisals.Remove(3);
        test.Ignored.Clear();
        await Open();
        library.Tags.Choices.Single(x => x.Name == "Action").IncludeCommand.Execute(null);

        await recommendations.FindCommand.ExecuteAsync(null);

        Assert.NotEmpty(recommendations.Cards);
    }

    [Fact]
    public async Task ShowsFailuresAndCanBeRetried()
    {
        test.Store.Setup(x => x.GetCards(It.IsAny<IReadOnlyCollection<uint>>(), It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new SteamStoreException("Busy."));
        await Open();

        await recommendations.FindCommand.ExecuteAsync(null);

        Assert.Equal("Busy.", recommendations.ErrorMessage);
        Assert.False(recommendations.IsSearching);
        Assert.True(recommendations.CanLoadMore);
    }

    [Fact]
    public async Task ClosingTheLibraryForgetsTheSuggestions()
    {
        await Open();
        await recommendations.FindCommand.ExecuteAsync(null);

        library.Close();

        Assert.Empty(recommendations.Cards);
        Assert.Empty(recommendations.Summary);
        Assert.False(recommendations.CanLoadMore);
        Assert.NotEmpty(recommendations.Message);
        Assert.False(recommendations.FindCommand.CanExecute(null));
    }

    [Fact]
    public void ACardWithoutASummaryShowsTheStartOfTheFullDescription()
    {
        StoreGameDetails details = new() { Game = new() { AppId = 1, Name = "Old" }, Description = "First line\nSecond line" };

        RecommendationCard card = new(Mock.Of<IGameEntry>(), details, [], new TagFilter(), Mock.Of<IImageLoader>());

        Assert.Equal("First line Second line", card.Description);
        Assert.Empty(card.SimilarText);
    }

    private Task Open()
    {
        test.Resumes(test.SignIn(new OwnedGame { AppId = 4, Name = "Owned one" }));
        return library.Open(test.Session);
    }
}
