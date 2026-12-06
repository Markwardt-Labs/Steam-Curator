namespace Markwardt.SteamCurator.Tests;

public sealed class RecommenderTests
{
    private readonly Mock<ISteamStore> store = new();
    private readonly RecommendationFilters choices = new();
    private readonly Mock<ISimilarCache> cache = new();
    private readonly Mock<Random> chance = new();
    private readonly Recommender recommender;

    public RecommenderTests()
    {
        choices.Tags.SetTags([new() { Id = 1, Name = "Action" }, new() { Id = 2, Name = "Puzzle" }]);
        // Down the middle, so that games are drawn from in their order and no score is moved.
        chance.Setup(x => x.NextDouble()).Returns(0.5);
        cache.Setup(x => x.Load(It.IsAny<uint>(), It.IsAny<string>(), It.IsAny<int>(), It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((IReadOnlyList<StoreGame>?)null);
        cache.Setup(x => x.Count(It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new SimilarFrequencies { Lists = 0, Games = new Dictionary<uint, int>() });
        store.Setup(x => x.Search(It.IsAny<StoreSearchQuery>(), It.IsAny<CancellationToken>())).ReturnsAsync(new StoreSearchPage { AppIds = [], Total = 0 });
        store.Setup(x => x.GetGames(It.IsAny<IReadOnlyCollection<uint>>(), It.IsAny<string>(), It.IsAny<CancellationToken>())).ReturnsAsync([]);
        recommender = new(store.Object, cache.Object, chance.Object);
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
    [InlineData(30, 30, 30, 12, 6, 4)]
    [InlineData(30, 1, 30, 17, 1, 4)]
    [InlineData(12, 1, 30, 12, 1, 9)]
    [InlineData(12, 1, 2, 12, 1, 2)]
    [InlineData(1, 30, 30, 1, 17, 4)]
    [InlineData(1, 5, 30, 1, 5, 16)]
    [InlineData(30, 30, 0, 12, 10, 0)]
    [InlineData(30, 4, 0, 18, 4, 0)]
    [InlineData(30, 0, 0, 22, 0, 0)]
    [InlineData(0, 0, 30, 0, 0, 22)]
    [InlineData(0, 0, 3, 0, 0, 3)]
    public async Task DrawsFromAShareOfEachAppraisalMakingUpWhatOneLacksFromTheOthers(
        int favorite, int love, int like, int favoriteDrawn, int loveDrawn, int likeDrawn)
    {
        List<IGameEntry> appraised = [.. Seeds(100, favorite, Appraisal.Favorite), .. Seeds(200, love, Appraisal.Love), .. Seeds(300, like, Appraisal.Like)];
        Nothing();

        RecommendationResult result = await recommender.Recommend(appraised, [], choices, _ => false, "US", cancellation: TestContext.Current.CancellationToken);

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
        Recommender unsettled = new(store.Object, cache.Object, new Random(1));
        List<IGameEntry> appraised = Seeds(100, 30, Appraisal.Favorite);
        Nothing();
        HashSet<string> sets = [];

        for (int i = 0; i < 5; i++)
        {
            store.Invocations.Clear();
            await unsettled.Recommend(appraised, [], choices, _ => false, "US", cancellation: TestContext.Current.CancellationToken);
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
    public async Task SimilarGamesKeptRecentlyAreNotAskedForAgain()
    {
        Similar(2, Game(101, "From the store"));
        cache.Setup(x => x.Load(1, "US", 200, string.Empty, It.IsAny<CancellationToken>())).ReturnsAsync([Game(100, "From the cache")]);

        RecommendationResult result = await Recommend(Seed(1, "Kept", Appraisal.Like), Seed(2, "Fresh", Appraisal.Like));

        Assert.Equal(["From the cache", "From the store"], result.Games.Select(x => x.Game.Name).Order());
        Verify(1, Times.Never());
        Verify(2, Times.Once());
        cache.Verify(x => x.Save(2, "US", 200, string.Empty, It.Is<IReadOnlyList<StoreGame>>(g => g.Single().AppId == 101), It.IsAny<CancellationToken>()), Times.Once);
        cache.Verify(x => x.Save(1, It.IsAny<string>(), It.IsAny<int>(), It.IsAny<string>(), It.IsAny<IReadOnlyList<StoreGame>>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task ListsAreKeptApartByTheTagsTheyWereNarrowedBy()
    {
        choices.Tags.Choices.Single(x => x.Name == "Action").IncludeCommand.Execute(null);
        choices.Tags.Choices.Single(x => x.Name == "Puzzle").ExcludeCommand.Execute(null);
        Similar(1, Game(100, "Fits", 1));

        await Recommend(Seed(1, "Action", Appraisal.Love, 1));

        cache.Verify(x => x.Load(1, "US", 200, "1|2", It.IsAny<CancellationToken>()), Times.Once);
        cache.Verify(x => x.Save(1, "US", 200, "1|2", It.IsAny<IReadOnlyList<StoreGame>>(), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task AFailedReadIsNotKept()
    {
        Fail(1);

        await Assert.ThrowsAsync<SteamStoreException>(() => Recommend(Seed(1, "Bad", Appraisal.Like)));

        cache.Verify(x => x.Save(It.IsAny<uint>(), It.IsAny<string>(), It.IsAny<int>(), It.IsAny<string>(), It.IsAny<IReadOnlyList<StoreGame>>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task GamesInManyOfTheKeptListsAreLowered()
    {
        Similar(1, Game(100, "Everywhere"), Game(101, "Rarer"));
        cache.Setup(x => x.Count("US", It.IsAny<CancellationToken>())).ReturnsAsync(new SimilarFrequencies { Lists = 10, Games = new Dictionary<uint, int> { [100] = 10, [101] = 1 } });

        RecommendationResult result = await Recommend(Seed(1, "Best", Appraisal.Favorite));

        Assert.Equal(["Rarer", "Everywhere"], result.Games.Select(x => x.Game.Name));
    }

    [Fact]
    public async Task NothingIsLoweredUntilSeveralListsAreKept()
    {
        Similar(1, Game(100, "Everywhere"), Game(101, "Rarer"));
        cache.Setup(x => x.Count("US", It.IsAny<CancellationToken>())).ReturnsAsync(new SimilarFrequencies { Lists = 7, Games = new Dictionary<uint, int> { [100] = 7 } });

        RecommendationResult result = await Recommend(Seed(1, "Best", Appraisal.Favorite));

        Assert.Equal(["Everywhere", "Rarer"], result.Games.Select(x => x.Game.Name));
    }

    [Fact]
    public async Task GamesWithTagsLikeThoseOfTheGamesTheUserLikesRankHigher()
    {
        Similar(1, Game(100, "Other tags", 7, 8), Game(101, "Liked tags", 1, 2));

        RecommendationResult result = await Recommend(Seed(1, "Best", Appraisal.Favorite, 1, 2), Seed(2, "Also liked", Appraisal.Hate, 5, 6));

        Assert.Equal(["Liked tags", "Other tags"], result.Games.Select(x => x.Game.Name));
    }

    [Fact]
    public async Task GamesWithTagsLikeThoseOfDislikedAndDismissedGamesRankLower()
    {
        Similar(1, Game(100, "Disliked tags", 5, 6), Game(101, "Dismissed tags", 8, 9), Game(102, "Neutral tags", 20, 21), Game(103, "Liked tags", 1, 2));
        IGameEntry dismissed = new GameEntry(9, Mock.Of<IGameActions>()) { Info = Game(9, "Dismissed", 8, 9) };

        RecommendationResult result = await recommender.Recommend(
            [Seed(1, "Best", Appraisal.Favorite, 1, 2), Seed(3, "Disliked", Appraisal.Dislike, 5, 6)],
            [dismissed],
            choices,
            _ => false,
            "US",
            cancellation: TestContext.Current.CancellationToken);

        Assert.Equal(["Liked tags", "Neutral tags", "Dismissed tags", "Disliked tags"], result.Games.Select(x => x.Game.Name));
    }

    [Fact]
    public async Task TagsThatLikedAndDislikedGamesShareDoNotCountAgainstAGame()
    {
        Similar(1, Game(100, "Shared tags", 1), Game(101, "Unknown tags", 99));

        RecommendationResult result = await Recommend(Seed(1, "Best", Appraisal.Favorite, 1), Seed(2, "Disliked", Appraisal.Dislike, 1));

        Assert.Equal(["Shared tags", "Unknown tags"], result.Games.Select(x => x.Game.Name));
    }

    // The closest game's reviews, and whether it stays ahead of the next, which is not reviewed worse and has none of its own.
    [Theory]
    [InlineData(10, 1, true)]
    [InlineData(60, 5, true)]
    [InlineData(10, 5000, false)]
    [InlineData(40, 30, false)]
    [InlineData(95, 5, true)]
    public async Task FewReviewsSayLessAboutAGameThanManyDo(int percent, int count, bool staysAhead)
    {
        Similar(1, Game(100, "Closest") with { ReviewPercent = percent, ReviewCount = count }, Game(101, "Next") with { ReviewPercent = 90, ReviewCount = 1000 });

        RecommendationResult result = await Recommend(Seed(1, "Best", Appraisal.Favorite));

        Assert.Equal(staysAhead ? "Closest" : "Next", result.Games[0].Game.Name);
    }

    [Fact]
    public async Task DrawsFromGamesLeastLikeThoseAlreadyDrawn()
    {
        List<IGameEntry> appraised = [.. Enumerable.Range(1, 40).Select(x => x == 26 ? Seed(26, "Different", Appraisal.Favorite, 9) : Seed((uint)x, $"Game {x}", Appraisal.Favorite, 1, 2, 3))];
        Nothing();

        await recommender.Recommend(appraised, [], choices, _ => false, "US", cancellation: TestContext.Current.CancellationToken);

        // Drawn in order, the first 22 would leave it out.
        Assert.Contains(26u, Asked());
        Assert.Equal(22, Asked().Count);
    }

    [Fact]
    public async Task NextTimeDrawsFromGamesNotDrawnFromThisTime()
    {
        List<IGameEntry> appraised = Seeds(100, 40, Appraisal.Favorite);
        Nothing();

        await recommender.Recommend(appraised, [], choices, _ => false, "US", cancellation: TestContext.Current.CancellationToken);
        List<uint> first = Asked();
        store.Invocations.Clear();
        await recommender.Recommend(appraised, [], choices, _ => false, "US", cancellation: TestContext.Current.CancellationToken);
        List<uint> second = Asked();

        Assert.Equal(22, first.Count);
        Assert.Equal(22, second.Count);
        Assert.Equal(18, second.Except(first).Count());
        Assert.Equal(Enumerable.Range(100, 40).Select(x => (uint)x).Order(), first.Union(second).Order());
    }

    [Fact]
    public async Task GamesFoundBySearchingTheTagsTheUserLikesAreSuggestedToo()
    {
        Nothing();
        Similar(1, Game(100, "Similar", 1, 2));
        Search([200, 201, 202]);
        Details(Game(200, "By tags", 1, 2), Game(201, "Not yet out", 1, 2) with { IsComingSoon = true }, Game(202, "Appraised", 1, 2));

        RecommendationResult result = await Recommend(
            id => id == 202, Seed(1, "A", Appraisal.Favorite, 1, 2), Seed(2, "B", Appraisal.Favorite, 1, 2), Seed(3, "C", Appraisal.Love, 1, 2));

        Recommendation found = result.Games.Single(x => x.Game.Name == "By tags");
        Assert.True(found.IsFromTags);
        Assert.Empty(found.SimilarTo);
        Assert.False(result.Games.Single(x => x.Game.Name == "Similar").IsFromTags);
        Assert.DoesNotContain(result.Games, x => x.Game.AppId is 201 or 202);
        store.Verify(x => x.Search(
            It.Is<StoreSearchQuery>(q => q.IncludedTags.Order().SequenceEqual(new[] { 1, 2 }) && q.Order == StoreSearchOrder.Rating && q.Country == "US"),
            It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task TheTagSearchKeepsTheUsersOwnFiltersAndNeedsTagsSeveralGamesShare()
    {
        Nothing();
        choices.Tags.Choices.Single(x => x.Name == "Puzzle").ExcludeCommand.Execute(null);
        Similar(1, Game(100, "Similar", 1, 3));
        Search([]);

        await Recommend(Seed(1, "A", Appraisal.Favorite, 1, 3), Seed(2, "B", Appraisal.Favorite, 1, 3), Seed(4, "Rare", Appraisal.Favorite, 7));

        store.Verify(x => x.Search(
            It.Is<StoreSearchQuery>(q => q.IncludedTags.Order().SequenceEqual(new[] { 1, 3 }) && q.ExcludedTags.SequenceEqual(new[] { 2 })),
            It.IsAny<CancellationToken>()), Times.Once);
        store.Verify(x => x.GetGames(It.IsAny<IReadOnlyCollection<uint>>(), It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task NoTagSearchIsMadeWithoutTagsSeveralLikedGamesShare()
    {
        Nothing();
        Similar(1, Game(100, "Similar", 1));

        await Recommend(Seed(1, "A", Appraisal.Favorite, 1), Seed(2, "B", Appraisal.Favorite, 2));

        store.Verify(x => x.Search(It.IsAny<StoreSearchQuery>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task AFailedTagSearchLeavesTheSuggestionsIncomplete()
    {
        Nothing();
        Similar(1, Game(100, "Similar", 1, 2));
        store.Setup(x => x.Search(It.IsAny<StoreSearchQuery>(), It.IsAny<CancellationToken>())).ThrowsAsync(new SteamStoreException("Too busy."));

        RecommendationResult result = await Recommend(Seed(1, "A", Appraisal.Favorite, 1, 2), Seed(2, "B", Appraisal.Favorite, 1, 2));

        Assert.Equal(["Similar"], result.Games.Select(x => x.Game.Name));
        Assert.Contains("incomplete. Too busy.", result.Problem);
    }

    [Fact]
    public async Task GamesLikeTheSameAppraisedGameAreSpreadOutSoOthersComeEarlier()
    {
        Similar(1, [.. Enumerable.Range(0, 20).Select(x => Game((uint)(100 + x), $"A {x}"))]);
        Similar(2, [.. Enumerable.Range(0, 20).Select(x => Game((uint)(500 + x), $"Filler {x}")), .. Enumerable.Range(0, 5).Select(x => Game((uint)(300 + x), $"B {x}"))]);

        RecommendationResult result = await Recommend(id => id is >= 500 and < 600, Seed(1, "A", Appraisal.Favorite), Seed(2, "B", Appraisal.Favorite));

        List<string> names = result.Games.Select(x => x.Game.Name).ToList();
        Assert.Equal("A 0", names[0]);
        Assert.True(names.IndexOf("B 0") < names.IndexOf("A 19"));
    }

    [Fact]
    public async Task OnlyTheScoreOfAGameIsChangedBySpreadingNotWhichGamesAreSuggested()
    {
        Similar(1, [.. Enumerable.Range(0, 30).Select(x => Game((uint)(100 + x), $"A {x}"))]);

        RecommendationResult result = await Recommend(Seed(1, "A", Appraisal.Favorite));

        Assert.Equal(30, result.Games.Count);
        Assert.Equal(30, result.Games.Select(x => x.Game.AppId).Distinct().Count());
        Assert.Equal(Enumerable.Range(100, 30).Select(x => (uint)x), result.Games.Select(x => x.Game.AppId));
    }

    [Fact]
    public async Task ChanceShufflesCloseScoresButNotFarApartOnes()
    {
        Recommender unsettled = new(store.Object, cache.Object, new Random(1));
        StoreGame twice = Game(99, "Matched twice");
        Similar(1, [.. Enumerable.Range(100, 20).Select(x => Game((uint)x, $"Game {x}")), twice]);
        Similar(2, twice);
        List<IGameEntry> appraised = [Seed(1, "A", Appraisal.Like), Seed(2, "B", Appraisal.Like)];
        HashSet<string> orders = [];

        for (int i = 0; i < 5; i++)
        {
            RecommendationResult result = await unsettled.Recommend(appraised, [], choices, _ => false, "US", cancellation: TestContext.Current.CancellationToken);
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

        await Assert.ThrowsAsync<SteamStoreException>(() => recommender.Recommend(seeds, [], choices, _ => false, "US", cancellation: TestContext.Current.CancellationToken));

        Assert.Equal(3, store.Invocations.Count);
    }

    private List<IGameEntry> Seeds(int first, int count, Appraisal appraisal)
        => Enumerable.Range(first, count).Select(x => Seed((uint)x, $"Game {x}", appraisal)).ToList();

    private void Nothing()
        => store.Setup(x => x.GetSimilar(It.IsAny<uint>(), It.IsAny<IReadOnlyCollection<int>>(), It.IsAny<IReadOnlyCollection<int>>(), It.IsAny<int>(), It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync([]);

    // The games whose similar games were asked for.
    private List<uint> Asked()
        => store.Invocations.Where(x => x.Method.Name == nameof(ISteamStore.GetSimilar)).Select(x => (uint)x.Arguments[0]).ToList();

    private Task<RecommendationResult> Recommend(params IGameEntry[] appraised)
        => Recommend(_ => false, appraised);

    private Task<RecommendationResult> Recommend(Func<uint, bool> isExcluded, params IGameEntry[] appraised)
        => recommender.Recommend(appraised, [], choices, isExcluded, "US", cancellation: TestContext.Current.CancellationToken);

    private IGameEntry Seed(uint appId, string name, Appraisal appraisal, params int[] tagIds)
        => new GameEntry(appId, Mock.Of<IGameActions>()) { Appraisal = appraisal, Info = Game(appId, name, tagIds) };

    private StoreGame Game(uint appId, string name, params int[] tagIds)
        => new() { AppId = appId, Name = name, TagIds = tagIds };

    private void Similar(uint appId, params StoreGame[] games)
        => Setup(appId).ReturnsAsync(games);

    private void Search(params uint[] appIds)
        => store.Setup(x => x.Search(It.IsAny<StoreSearchQuery>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new StoreSearchPage { AppIds = appIds, Total = appIds.Length });

    private void Details(params StoreGame[] games)
        => store.Setup(x => x.GetGames(It.IsAny<IReadOnlyCollection<uint>>(), It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(games);

    private void Fail(uint appId)
        => Setup(appId).ThrowsAsync(new SteamStoreException("Busy."));

    private ISetup<ISteamStore, Task<IReadOnlyList<StoreGame>>> Setup(uint appId)
        => store.Setup(x => x.GetSimilar(appId, It.IsAny<IReadOnlyCollection<int>>(), It.IsAny<IReadOnlyCollection<int>>(), It.IsAny<int>(), It.IsAny<string>(), It.IsAny<CancellationToken>()));

    private void Verify(uint appId, Times times)
        => store.Verify(x => x.GetSimilar(appId, It.IsAny<IReadOnlyCollection<int>>(), It.IsAny<IReadOnlyCollection<int>>(), It.IsAny<int>(), It.IsAny<string>(), It.IsAny<CancellationToken>()), times);
}
