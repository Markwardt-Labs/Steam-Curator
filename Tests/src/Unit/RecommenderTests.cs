namespace Markwardt.SteamCurator.Tests;

public sealed class RecommenderTests
{
    private readonly Mock<ISteamStore> store = new();
    private readonly TestChoices choices = new();
    private readonly Recommender recommender;

    public RecommenderTests()
    {
        choices.Tags.SetTags([new() { Id = 1, Name = "Action" }, new() { Id = 2, Name = "Puzzle" }]);
        recommender = new(store.Object);
    }

    [Fact]
    public async Task SuggestsGamesLikeTheHighestAppraisedFirst()
    {
        Similar(1, Game(100, "From favorite"), Game(101, "Shared"));
        Similar(2, Game(102, "From like"), Game(101, "Shared"));

        RecommendationResult result = await Recommend(Seed(2, "Liked", Appraisal.Like), Seed(1, "Best", Appraisal.Favorite));

        Assert.Equal(["Shared", "From favorite", "From like"], result.Games.Select(x => x.Game.Name));
        Assert.Equal(["Best", "Liked"], result.Games[0].SimilarTo);
        Assert.Equal(2, result.SeedCount);
        Assert.Null(result.Problem);
    }

    [Fact]
    public async Task DislikedGamesAreNeitherDrawnFromNorSuggested()
    {
        Similar(1, Game(3, "Disliked"), Game(100, "New"));

        RecommendationResult result = await Recommend(Seed(1, "Best", Appraisal.Favorite), Seed(2, "Hated", Appraisal.Hate), Seed(3, "Disliked", Appraisal.Dislike));

        Assert.Equal(["New"], result.Games.Select(x => x.Game.Name));
        Assert.Equal(1, result.SeedCount);
        Verify(2, Times.Never());
        Verify(3, Times.Never());
    }

    [Fact]
    public async Task BothTheSeedsAndTheSuggestionsPassTheFilters()
    {
        choices.Tags.Choices.Single(x => x.Name == "Action").IncludeCommand.Execute(null);
        choices.Tags.Choices.Single(x => x.Name == "Puzzle").ExcludeCommand.Execute(null);
        Similar(1, Game(100, "Quest One", 1), Game(101, "Quest Two", 1, 2), Game(102, "Quest Three"), Game(103, "Other", 1), Game(104, "Quest Four", 1));

        RecommendationResult result = await Recommend("quest", id => id == 104,
            Seed(1, "Old Quest", Appraisal.Love, 1), Seed(2, "Quest of puzzles", Appraisal.Favorite, 1, 2), Seed(3, "Unrelated", Appraisal.Favorite, 1));

        Assert.Equal(["Quest One"], result.Games.Select(x => x.Game.Name));
        Assert.Equal(1, result.SeedCount);
        store.Verify(x => x.GetSimilar(1, It.Is<IReadOnlyCollection<int>>(t => t.SequenceEqual(new[] { 1 })), It.Is<IReadOnlyCollection<int>>(t => t.SequenceEqual(new[] { 2 })), false, 500, "US", It.IsAny<CancellationToken>()));
    }

    [Fact]
    public async Task BothTheSeedsAndTheSuggestionsPassTheTraitFilter()
    {
        choices.Traits.Choices.Single(x => x.Name == "Cooperative").IncludeCommand.Execute(null);
        choices.Traits.Choices.Single(x => x.Name == "Adult").ExcludeCommand.Execute(null);
        Similar(
            1,
            Game(100, "Together") with { Traits = GameTraits.CoOp | GameTraits.Multiplayer },
            Game(101, "Alone") with { Traits = GameTraits.SinglePlayer },
            Game(102, "Grown ups") with { Traits = GameTraits.CoOp | GameTraits.Adult });
        IGameEntry alone = Seed(2, "Solo favorite", Appraisal.Favorite);
        IGameEntry together = Seed(1, "Shared favorite", Appraisal.Like);
        together.Info = together.Info! with { Traits = GameTraits.CoOp };

        RecommendationResult result = await Recommend(alone, together);

        Assert.Equal(["Together"], result.Games.Select(x => x.Game.Name));
        Assert.Equal(1, result.SeedCount);
        store.Verify(x => x.GetSimilar(1, It.IsAny<IReadOnlyCollection<int>>(), It.IsAny<IReadOnlyCollection<int>>(), false, 500, "US", It.IsAny<CancellationToken>()));
        Verify(2, Times.Never());
    }

    [Fact]
    public async Task TheRatingReleaseAndPriceFiltersApplyToTheSuggestionsOnly()
    {
        choices.Rating.Choose(new() { Minimum = 80 });
        choices.Release.Choose(new() { From = new(2025, 1, 1) });
        choices.Price.Choose(new() { Maximum = 20 });
        StoreGame fits = Game(100, "Fits") with { ReviewPercent = 90, Price = 10, ReleaseDate = DateTimeOffset.Now };
        Similar(
            1,
            fits,
            fits with { AppId = 101, Name = "Poor", ReviewPercent = 70 },
            fits with { AppId = 102, Name = "Dear", Price = 30 },
            fits with { AppId = 103, Name = "Old", ReleaseDate = DateTimeOffset.Now.AddYears(-20) },
            Game(104, "Unknown"));

        // The seed itself has no rating, price or release date.
        RecommendationResult result = await Recommend(Seed(1, "Best", Appraisal.Favorite));

        Assert.Equal(["Fits"], result.Games.Select(x => x.Game.Name));
        store.Verify(x => x.GetSimilar(1, It.IsAny<IReadOnlyCollection<int>>(), It.IsAny<IReadOnlyCollection<int>>(), false, 500, "US", It.IsAny<CancellationToken>()));
    }

    [Fact]
    public async Task TheAppraisalFilterChoosesWhichGamesAreDrawnFrom()
    {
        choices.Appraisals.Choose(new() { Maximum = Appraisal.Love });
        Similar(2, Game(100, "From love"));
        Similar(3, Game(101, "From like"));

        RecommendationResult result = await Recommend(
            Seed(1, "Best", Appraisal.Favorite), Seed(2, "Loved", Appraisal.Love), Seed(3, "Liked", Appraisal.Like), Seed(4, "Hated", Appraisal.Hate));

        Assert.Equal(2, result.SeedCount);
        Assert.Equal(["From love", "From like"], result.Games.Select(x => x.Game.Name));
        Verify(1, Times.Never());
        Verify(4, Times.Never());
        store.Verify(x => x.GetSimilar(2, It.IsAny<IReadOnlyCollection<int>>(), It.IsAny<IReadOnlyCollection<int>>(), false, 200, "US", It.IsAny<CancellationToken>()));
    }

    [Fact]
    public async Task UpcomingGamesAreAskedForWhenChosen()
    {
        choices.Release.Choose(new() { Period = ReleasePeriod.Upcoming });
        Similar(1, Game(100, "Soon") with { IsComingSoon = true }, Game(101, "Out"));

        RecommendationResult result = await Recommend(Seed(1, "Best", Appraisal.Favorite));

        Assert.Equal(["Soon"], result.Games.Select(x => x.Game.Name));
        store.Verify(x => x.GetSimilar(1, It.IsAny<IReadOnlyCollection<int>>(), It.IsAny<IReadOnlyCollection<int>>(), true, 500, "US", It.IsAny<CancellationToken>()));
    }

    [Fact]
    public async Task DrawsFromNoMoreThanTwelveGames()
    {
        List<IGameEntry> seeds = Enumerable.Range(1, 20).Select(x => Seed((uint)x, $"Game {x:00}", x > 15 ? Appraisal.Favorite : Appraisal.Like)).ToList();
        store.Setup(x => x.GetSimilar(It.IsAny<uint>(), It.IsAny<IReadOnlyCollection<int>>(), It.IsAny<IReadOnlyCollection<int>>(), It.IsAny<bool>(), It.IsAny<int>(), It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync([]);

        RecommendationResult result = await recommender.Recommend(seeds, choices, string.Empty, _ => false, "US", cancellation: TestContext.Current.CancellationToken);

        Assert.Equal(12, result.SeedCount);
        Verify(20, Times.Once());
        Verify(7, Times.Once());
        Verify(8, Times.Never());
    }

    [Fact]
    public async Task NothingAppraisedHighlyMeansNothingIsAsked()
    {
        RecommendationResult result = await Recommend(Seed(1, "Hated", Appraisal.Hate));

        Assert.Equal(0, result.SeedCount);
        Assert.Empty(result.Games);
        store.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task SomeFailuresStillGiveSuggestions()
    {
        Similar(1, Game(100, "New"));
        Fail(2);

        RecommendationResult result = await Recommend(Seed(1, "Good", Appraisal.Like), Seed(2, "Bad", Appraisal.Like));

        Assert.Single(result.Games);
        Assert.Contains("incomplete. Busy.", result.Problem);
    }

    [Fact]
    public async Task GivesUpAfterRepeatedFailures()
    {
        List<IGameEntry> seeds = Enumerable.Range(1, 8).Select(x => Seed((uint)x, $"Game {x}", Appraisal.Like)).ToList();
        for (uint appId = 1; appId <= 8; appId++)
        {
            Fail(appId);
        }

        await Assert.ThrowsAsync<SteamStoreException>(() => recommender.Recommend(seeds, choices, string.Empty, _ => false, "US", cancellation: TestContext.Current.CancellationToken));

        Assert.Equal(3, store.Invocations.Count);
    }

    private Task<RecommendationResult> Recommend(params IGameEntry[] appraised)
        => Recommend(string.Empty, _ => false, appraised);

    private Task<RecommendationResult> Recommend(string name, Func<uint, bool> isExcluded, params IGameEntry[] appraised)
        => recommender.Recommend(appraised, choices, name, isExcluded, "US", cancellation: TestContext.Current.CancellationToken);

    private IGameEntry Seed(uint appId, string name, Appraisal appraisal, params int[] tagIds)
        => new GameEntry(appId, Mock.Of<IGameActions>()) { Appraisal = appraisal, Info = Game(appId, name, tagIds) };

    private StoreGame Game(uint appId, string name, params int[] tagIds)
        => new() { AppId = appId, Name = name, TagIds = tagIds };

    private void Similar(uint appId, params StoreGame[] games)
        => Setup(appId).ReturnsAsync(games);

    private void Fail(uint appId)
        => Setup(appId).ThrowsAsync(new SteamStoreException("Busy."));

    private ISetup<ISteamStore, Task<IReadOnlyList<StoreGame>>> Setup(uint appId)
        => store.Setup(x => x.GetSimilar(appId, It.IsAny<IReadOnlyCollection<int>>(), It.IsAny<IReadOnlyCollection<int>>(), It.IsAny<bool>(), It.IsAny<int>(), It.IsAny<string>(), It.IsAny<CancellationToken>()));

    private void Verify(uint appId, Times times)
        => store.Verify(x => x.GetSimilar(appId, It.IsAny<IReadOnlyCollection<int>>(), It.IsAny<IReadOnlyCollection<int>>(), It.IsAny<bool>(), It.IsAny<int>(), It.IsAny<string>(), It.IsAny<CancellationToken>()), times);
}
