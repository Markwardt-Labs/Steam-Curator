namespace Markwardt.SteamCurator.Tests;

public sealed class RecommenderTests
{
    private readonly Mock<ISteamStore> store = new();
    private readonly RecommendationFilters choices = new();
    private readonly Mock<Random> chance = new();
    private readonly Recommender recommender;

    public RecommenderTests()
    {
        choices.Tags.SetTags([new() { Id = 1, Name = "Action" }, new() { Id = 2, Name = "Puzzle" }]);
        // Down the middle, so that games are drawn from in their order and no score is moved.
        chance.Setup(x => x.NextDouble()).Returns(0.5);
        recommender = new(store.Object, chance.Object);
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
    public async Task BothTheSeedsAndTheSuggestionsPassTheTagFilter()
    {
        choices.Tags.Choices.Single(x => x.Name == "Action").IncludeCommand.Execute(null);
        choices.Tags.Choices.Single(x => x.Name == "Puzzle").ExcludeCommand.Execute(null);
        Similar(1, Game(100, "Fits", 1), Game(101, "Both", 1, 2), Game(102, "Neither"), Game(103, "Left out", 1));

        RecommendationResult result = await Recommend(id => id == 103,
            Seed(1, "Action", Appraisal.Love, 1), Seed(2, "Puzzling action", Appraisal.Favorite, 1, 2), Seed(3, "Untagged", Appraisal.Favorite));

        Assert.Equal(["Fits"], result.Games.Select(x => x.Game.Name));
        Assert.Equal(1, result.SeedCount);

        // The store narrows by tag itself, so no more games than usual are asked for.
        store.Verify(x => x.GetSimilar(1, It.Is<IReadOnlyCollection<int>>(t => t.SequenceEqual(new[] { 1 })), It.Is<IReadOnlyCollection<int>>(t => t.SequenceEqual(new[] { 2 })), 200, "US", It.IsAny<CancellationToken>()));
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
        store.Verify(x => x.GetSimilar(1, It.IsAny<IReadOnlyCollection<int>>(), It.IsAny<IReadOnlyCollection<int>>(), 500, "US", It.IsAny<CancellationToken>()));
        Verify(2, Times.Never());
    }

    // Games appraised Favorite, Love and Like, then how many of each are drawn from.
    [Theory]
    [InlineData(20, 20, 20, 8, 4, 2)]
    [InlineData(20, 1, 20, 11, 1, 2)]
    [InlineData(8, 1, 20, 8, 1, 5)]
    [InlineData(8, 1, 2, 8, 1, 2)]
    [InlineData(1, 20, 20, 1, 11, 2)]
    [InlineData(1, 5, 20, 1, 5, 8)]
    [InlineData(20, 20, 0, 8, 6, 0)]
    [InlineData(20, 4, 0, 10, 4, 0)]
    [InlineData(20, 0, 0, 14, 0, 0)]
    [InlineData(0, 0, 20, 0, 0, 14)]
    [InlineData(0, 0, 3, 0, 0, 3)]
    public async Task DrawsFromAShareOfEachAppraisalMakingUpWhatOneLacksFromTheOthers(
        int favorite, int love, int like, int favoriteDrawn, int loveDrawn, int likeDrawn)
    {
        List<IGameEntry> appraised = [.. Seeds(100, favorite, Appraisal.Favorite), .. Seeds(200, love, Appraisal.Love), .. Seeds(300, like, Appraisal.Like)];
        Nothing();

        RecommendationResult result = await recommender.Recommend(appraised, choices, _ => false, "US", cancellation: TestContext.Current.CancellationToken);

        List<uint> asked = Asked();
        Assert.Equal(favoriteDrawn + loveDrawn + likeDrawn, result.SeedCount);
        Assert.Equal(result.SeedCount, asked.Distinct().Count());
        Assert.Equal(
            (favoriteDrawn, loveDrawn, likeDrawn),
            (asked.Count(x => x < 200), asked.Count(x => x is >= 200 and < 300), asked.Count(x => x >= 300)));
    }

    [Fact]
    public async Task DrawsFromADifferentSetEachTime()
    {
        Recommender unsettled = new(store.Object, new Random(1));
        List<IGameEntry> appraised = Seeds(100, 30, Appraisal.Favorite);
        Nothing();
        HashSet<string> sets = [];

        for (int i = 0; i < 5; i++)
        {
            store.Invocations.Clear();
            await unsettled.Recommend(appraised, choices, _ => false, "US", cancellation: TestContext.Current.CancellationToken);
            sets.Add(string.Join(',', Asked().Order()));
        }

        Assert.Equal(5, sets.Count);
    }

    [Fact]
    public async Task MoreMatchesAndBetterAppraisedOnesRankHigher()
    {
        Similar(1, Game(100, "One like"), Game(101, "Two likes"), Game(102, "Three likes"));
        Similar(2, Game(103, "Filler"), Game(101, "Two likes"), Game(102, "Three likes"));
        Similar(3, Game(104, "Other filler"), Game(105, "More filler"), Game(102, "Three likes"));
        Similar(4, Game(106, "One favorite"));

        // Two games appraised Like are all their share, and the third makes up for a missing Love.
        RecommendationResult result = await Recommend(
            Seed(1, "A", Appraisal.Like), Seed(2, "B", Appraisal.Like), Seed(3, "C", Appraisal.Like), Seed(4, "D", Appraisal.Favorite));

        // A favorite's match is worth four likes.
        Assert.Equal(["One favorite", "Three likes", "Two likes"], result.Games.Take(3).Select(x => x.Game.Name));
    }

    [Fact]
    public async Task TheNumberOfMatchesCountsForMoreThanHowCloseTheyAre()
    {
        StoreGame[] filler = Enumerable.Range(1000, 150).Select(x => Game((uint)x, $"Filler {x}")).ToArray();
        Similar(1, [Game(100, "Closest"), .. filler, Game(101, "Far down both")]);
        Similar(2, [.. filler, Game(101, "Far down both")]);

        RecommendationResult result = await Recommend(Seed(1, "A", Appraisal.Like), Seed(2, "B", Appraisal.Like));

        List<string> names = result.Games.Select(x => x.Game.Name).ToList();
        Assert.True(names.IndexOf("Far down both") < names.IndexOf("Closest"));
    }

    // The reviews of the closest game and of the next, and whether the closest stays ahead.
    [Theory]
    [InlineData(70, 100, true)]
    [InlineData(75, 95, true)]
    [InlineData(null, 100, true)]
    [InlineData(69, 70, false)]
    [InlineData(50, 70, false)]
    [InlineData(30, 40, false)]
    public async Task OnlyReviewsBelowSeventyPercentPositiveCountAgainstAGame(int? closest, int next, bool staysAhead)
    {
        Similar(1, Game(100, "Closest") with { ReviewPercent = closest, ReviewCount = 1000 }, Game(101, "Next") with { ReviewPercent = next, ReviewCount = 1000 });

        RecommendationResult result = await Recommend(Seed(1, "Best", Appraisal.Favorite));

        Assert.Equal(staysAhead ? "Closest" : "Next", result.Games[0].Game.Name);
    }

    [Fact]
    public async Task ChanceShufflesCloseScoresButNotFarApartOnes()
    {
        Recommender unsettled = new(store.Object, new Random(1));
        StoreGame twice = Game(99, "Matched twice");
        Similar(1, [.. Enumerable.Range(100, 20).Select(x => Game((uint)x, $"Game {x}")), twice]);
        Similar(2, twice);
        List<IGameEntry> appraised = [Seed(1, "A", Appraisal.Like), Seed(2, "B", Appraisal.Like)];
        HashSet<string> orders = [];

        for (int i = 0; i < 5; i++)
        {
            RecommendationResult result = await unsettled.Recommend(appraised, choices, _ => false, "US", cancellation: TestContext.Current.CancellationToken);
            Assert.Equal("Matched twice", result.Games[0].Game.Name);
            orders.Add(string.Join(',', result.Games.Select(x => x.Game.AppId)));
        }

        Assert.Equal(5, orders.Count);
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

        await Assert.ThrowsAsync<SteamStoreException>(() => recommender.Recommend(seeds, choices, _ => false, "US", cancellation: TestContext.Current.CancellationToken));

        Assert.Equal(3, store.Invocations.Count);
    }

    private List<IGameEntry> Seeds(int first, int count, Appraisal appraisal)
        => Enumerable.Range(first, count).Select(x => Seed((uint)x, $"Game {x}", appraisal)).ToList();

    private void Nothing()
        => store.Setup(x => x.GetSimilar(It.IsAny<uint>(), It.IsAny<IReadOnlyCollection<int>>(), It.IsAny<IReadOnlyCollection<int>>(), It.IsAny<int>(), It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync([]);

    // The games whose similar games were asked for.
    private List<uint> Asked()
        => store.Invocations.Select(x => (uint)x.Arguments[0]).ToList();

    private Task<RecommendationResult> Recommend(params IGameEntry[] appraised)
        => Recommend(_ => false, appraised);

    private Task<RecommendationResult> Recommend(Func<uint, bool> isExcluded, params IGameEntry[] appraised)
        => recommender.Recommend(appraised, choices, isExcluded, "US", cancellation: TestContext.Current.CancellationToken);

    private IGameEntry Seed(uint appId, string name, Appraisal appraisal, params int[] tagIds)
        => new GameEntry(appId, Mock.Of<IGameActions>()) { Appraisal = appraisal, Info = Game(appId, name, tagIds) };

    private StoreGame Game(uint appId, string name, params int[] tagIds)
        => new() { AppId = appId, Name = name, TagIds = tagIds };

    private void Similar(uint appId, params StoreGame[] games)
        => Setup(appId).ReturnsAsync(games);

    private void Fail(uint appId)
        => Setup(appId).ThrowsAsync(new SteamStoreException("Busy."));

    private ISetup<ISteamStore, Task<IReadOnlyList<StoreGame>>> Setup(uint appId)
        => store.Setup(x => x.GetSimilar(appId, It.IsAny<IReadOnlyCollection<int>>(), It.IsAny<IReadOnlyCollection<int>>(), It.IsAny<int>(), It.IsAny<string>(), It.IsAny<CancellationToken>()));

    private void Verify(uint appId, Times times)
        => store.Verify(x => x.GetSimilar(appId, It.IsAny<IReadOnlyCollection<int>>(), It.IsAny<IReadOnlyCollection<int>>(), It.IsAny<int>(), It.IsAny<string>(), It.IsAny<CancellationToken>()), times);
}
