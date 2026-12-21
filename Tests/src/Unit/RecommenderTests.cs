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

    [Fact]
    public async Task OnlyTheSuggestionsPassTheRatingReviewCountReleaseAndPriceFilters()
    {
        choices.Rating.MinimumText = "80";
        choices.ReviewCount.MinimumText = "100";
        choices.Release.Choose(new() { Period = ReleasePeriod.ThisYear });
        choices.Price.MaximumText = "20";
        DateTimeOffset recent = DateTimeOffset.Now.AddDays(-1);
        StoreGame good = Game(100, "Good") with { ReviewPercent = 90, ReviewCount = 500, ReleaseDate = recent, Price = 10 };
        Similar(
            1,
            good,
            good with { AppId = 101, Name = "Disliked", ReviewPercent = 50 },
            good with { AppId = 102, Name = "Obscure", ReviewCount = 5 },
            good with { AppId = 103, Name = "Old", ReleaseDate = recent.AddYears(-3) },
            good with { AppId = 104, Name = "Dear", Price = 60 },
            good with { AppId = 105, Name = "Unpriced", Price = null },
            good with { AppId = 106, Name = "Unreleased", IsComingSoon = true });
        IGameEntry seed = Seed(1, "Poor and old", Appraisal.Favorite);
        seed.Info = seed.Info! with { ReviewPercent = 10, ReviewCount = 1, ReleaseDate = recent.AddYears(-9), Price = 99 };

        RecommendationResult result = await Recommend(seed);

        Assert.Equal(["Good"], result.Games.Select(x => x.Game.Name));
        Assert.Equal(1, result.SeedCount);
        store.Verify(x => x.GetSimilar(1, It.IsAny<IReadOnlyCollection<int>>(), It.IsAny<IReadOnlyCollection<int>>(), 500, "US", It.IsAny<CancellationToken>()));
    }

    [Fact]
    public async Task NoMoreGamesAreAskedForWithoutOneOfTheFiltersThatIsSiftedHere()
    {
        Similar(1, Game(100, "Any"));

        await Recommend(Seed(1, "Seed", Appraisal.Favorite));

        store.Verify(x => x.GetSimilar(1, It.IsAny<IReadOnlyCollection<int>>(), It.IsAny<IReadOnlyCollection<int>>(), 200, "US", It.IsAny<CancellationToken>()));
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

        RecommendationResult result = await recommender.Recommend(appraised, [], [], choices, _ => false, "US", cancellation: TestContext.Current.CancellationToken);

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
            await unsettled.Recommend(appraised, [], [], choices, _ => false, "US", cancellation: TestContext.Current.CancellationToken);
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
    [InlineData(70, 70, true)]
    [InlineData(80, 80, true)]
    [InlineData(70, 100, false)]
    [InlineData(75, 95, false)]
    [InlineData(null, 100, false)]
    [InlineData(null, 70, true)]
    [InlineData(95, 70, true)]
    [InlineData(69, 70, false)]
    [InlineData(50, 70, false)]
    [InlineData(30, 40, false)]
    public async Task BetterReviewsRaiseAGameAndThoseBelowSeventyPercentPositiveLowerIt(int? closest, int next, bool staysAhead)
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
            [],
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
        Similar(1, Game(100, "Closest") with { ReviewPercent = percent, ReviewCount = count }, Game(101, "Next") with { ReviewPercent = 70, ReviewCount = 1000 });

        RecommendationResult result = await Recommend(Seed(1, "Best", Appraisal.Favorite));

        Assert.Equal(staysAhead ? "Closest" : "Next", result.Games[0].Game.Name);
    }

    [Fact]
    public async Task ManyReviewsAtAHighPercentageRaiseAGameMoreThanAFewDo()
    {
        Similar(
            1,
            Game(100, "Few") with { ReviewPercent = 98, ReviewCount = 3 },
            Game(101, "Many") with { ReviewPercent = 98, ReviewCount = 5000 },
            Game(102, "Middling") with { ReviewPercent = 85, ReviewCount = 5000 });

        RecommendationResult result = await Recommend(Seed(1, "Best", Appraisal.Favorite));

        Assert.Equal(["Many", "Middling", "Few"], result.Games.Select(x => x.Game.Name));
    }

    [Fact]
    public async Task DrawsFromGamesLeastLikeThoseAlreadyDrawn()
    {
        List<IGameEntry> appraised = [.. Enumerable.Range(1, 40).Select(x => x == 26 ? Seed(26, "Different", Appraisal.Favorite, 9) : Seed((uint)x, $"Game {x}", Appraisal.Favorite, 1, 2, 3))];
        Nothing();

        await recommender.Recommend(appraised, [], [], choices, _ => false, "US", cancellation: TestContext.Current.CancellationToken);

        // Drawn in order, the first 22 would leave it out.
        Assert.Contains(26u, Asked());
        Assert.Equal(22, Asked().Count);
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
    public async Task APinnedTagIsSearchedByEvenWhenNoGamesShareIt()
    {
        Nothing();
        Similar(1, Game(100, "Similar", 1));
        Search([]);

        await recommender.Recommend(
            [Seed(1, "A", Appraisal.Favorite, 1), Seed(2, "B", Appraisal.Favorite, 2)], [], [], choices, _ => false, "US", pinnedTags: new Dictionary<int, bool> { [2] = true, [7] = true }, cancellation: TestContext.Current.CancellationToken);

        store.Verify(x => x.Search(It.Is<StoreSearchQuery>(q => q.IncludedTags.Order().SequenceEqual(new[] { 2, 7 })), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task TheResultNamesTheTagsTheGamesLeanTowardAndAwayFromAndThoseThatArePinned()
    {
        Nothing();
        List<IGameEntry> appraised =
        [
            Seed(1, "A", Appraisal.Favorite, 1),
            Seed(2, "B", Appraisal.Favorite, 1),
            Seed(3, "C", Appraisal.Dislike, 2),
            Seed(4, "D", Appraisal.Dislike, 2)
        ];

        RecommendationResult result = await recommender.Recommend(
            appraised, [], [], choices, _ => false, "US", pinnedTags: new Dictionary<int, bool> { [7] = true }, cancellation: TestContext.Current.CancellationToken);

        Assert.Equal([1, 7], result.LikedTags.Select(x => x.TagId).Order());
        Assert.Equal([2], result.DislikedTags.Select(x => x.TagId));
        Assert.True(result.LikedTags.Single(x => x.TagId == 7).IsPinned);
        Assert.False(result.LikedTags.Single(x => x.TagId == 1).IsPinned);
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
            RecommendationResult result = await unsettled.Recommend(appraised, [], [], choices, _ => false, "US", cancellation: TestContext.Current.CancellationToken);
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

        await Assert.ThrowsAsync<SteamStoreException>(() => recommender.Recommend(seeds, [], [], choices, _ => false, "US", cancellation: TestContext.Current.CancellationToken));

        Assert.Equal(3, store.Invocations.Count);
    }

    [Fact]
    public async Task AddedGamesAreUsedAsSeedsWhateverTheirAppraisalAndAreNotSuggested()
    {
        Similar(1, Game(100, "From favorite"));
        Similar(5, Game(101, "From added"), Game(5, "Unrated"), Game(100, "From favorite"));
        IGameEntry unrated = new GameEntry(5, Mock.Of<IGameActions>()) { Info = Game(5, "Unrated") };

        RecommendationResult result = await Recommend(new SeedChoice { Added = [unrated] }, Seed(1, "Best", Appraisal.Favorite));

        Assert.Equal(2, result.SeedCount);
        Assert.Equal(["Best", "Unrated"], Asked().Select(x => x == 1 ? "Best" : "Unrated").Order());
        Assert.Equal(["From favorite", "From added"], result.Games.Select(x => x.Game.Name));
        Assert.Equal(["Best", "Unrated"], result.Games[0].SimilarTo.Order());
        Assert.Equal(["Unrated"], result.Games[1].SimilarTo);
    }

    [Fact]
    public async Task AddedGamesAreUsedEvenWhenTheyFailTheFiltersThatDecideTheOthers()
    {
        choices.Tags.Choices.Single(x => x.Name == "Action").IncludeCommand.Execute(null);
        Similar(5, Game(100, "Action game", 1));
        IGameEntry untagged = new GameEntry(5, Mock.Of<IGameActions>()) { Appraisal = Appraisal.Hate, Info = Game(5, "Untagged") };

        RecommendationResult result = await Recommend(new SeedChoice { Added = [untagged] }, Seed(6, "Also untagged", Appraisal.Favorite));

        Assert.Equal([5u], Asked());
        Assert.Equal(["Action game"], result.Games.Select(x => x.Game.Name));
    }

    [Fact]
    public async Task AnAddedGameThatIsAlsoAppraisedIsOnlyDrawnFromOnce()
    {
        Nothing();
        IGameEntry[] appraised = [Seed(1, "Both", Appraisal.Favorite), Seed(2, "Other", Appraisal.Favorite)];

        RecommendationResult result = await Recommend(new SeedChoice { Added = [appraised[0]] }, appraised);

        Assert.Equal(2, result.SeedCount);
        Assert.Equal([1u, 2u], Asked().Order());
    }

    [Fact]
    public async Task AddedGamesComeOnTopOfWhatIsDrawn()
    {
        Nothing();
        IGameEntry[] added = [Seed(50, "Added one", Appraisal.Hate), Seed(51, "Added two", Appraisal.Like)];

        RecommendationResult result = await Recommend(
            new SeedChoice { Shares = [(Appraisal.Favorite, 1), (Appraisal.Love, 0), (Appraisal.Like, 0)], Added = added },
            [.. Seeds(100, 5, Appraisal.Favorite)]);

        Assert.Equal(3, result.SeedCount);
        Assert.Equal(2, Asked().Count(x => x is 50 or 51));
    }

    [Fact]
    public async Task RemovedGamesAreNeverDrawn()
    {
        Nothing();
        List<IGameEntry> appraised = Seeds(100, 14, Appraisal.Favorite);

        RecommendationResult result = await Recommend(new SeedChoice { Removed = new HashSet<uint> { 100, 101 } }, [.. appraised]);

        Assert.Equal(12, result.SeedCount);
        Assert.DoesNotContain(Asked(), x => x is 100 or 101);
    }

    [Fact]
    public async Task ARemovedGameIsStillNotSuggested()
    {
        Similar(1, Game(100, "New"), Game(2, "Removed"));

        RecommendationResult result = await Recommend(new SeedChoice { Removed = new HashSet<uint> { 2 } }, Seed(1, "Best", Appraisal.Favorite), Seed(2, "Removed", Appraisal.Favorite));

        Assert.Equal(["New"], result.Games.Select(x => x.Game.Name));
        Verify(2, Times.Never());
    }

    [Fact]
    public async Task AGameBothAddedAndRemovedIsNotUsed()
    {
        Nothing();
        IGameEntry both = Seed(7, "Both", Appraisal.Favorite);

        RecommendationResult result = await Recommend(new SeedChoice { Added = [both], Removed = new HashSet<uint> { 7 } });

        Assert.Equal(0, result.SeedCount);
        Assert.Empty(Asked());
    }

    [Theory]
    [InlineData(2, 0, 1, 2, 0, 1)]
    [InlineData(0, 0, 0, 0, 0, 0)]
    [InlineData(20, 20, 20, 5, 5, 5)]
    [InlineData(8, 0, 0, 5, 3, 0)]
    [InlineData(0, 0, 4, 0, 0, 4)]
    public async Task DrawsAsManyOfEachAppraisalAsChosen(int favorite, int love, int like, int favoriteDrawn, int loveDrawn, int likeDrawn)
    {
        List<IGameEntry> appraised = [.. Seeds(100, 5, Appraisal.Favorite), .. Seeds(200, 5, Appraisal.Love), .. Seeds(300, 5, Appraisal.Like)];
        Nothing();

        RecommendationResult result = await Recommend(
            new SeedChoice { Shares = [(Appraisal.Favorite, favorite), (Appraisal.Love, love), (Appraisal.Like, like)] }, [.. appraised]);

        List<uint> asked = Asked();
        Assert.Equal(favoriteDrawn + loveDrawn + likeDrawn, result.SeedCount);
        Assert.Equal(
            (favoriteDrawn, loveDrawn, likeDrawn),
            (asked.Count(x => x < 200), asked.Count(x => x is >= 200 and < 300), asked.Count(x => x >= 300)));
    }

    [Fact]
    public async Task TrackedGamesAreDrawnFromOnlyWhereTooFewAreAppraisedHighestPriorityFirst()
    {
        Nothing();
        IGameEntry[] tracked = [Tracked(10, "Priority one", Tracking.Priority), Tracked(11, "Priority two", Tracking.Priority), Tracked(12, "Tracked", Tracking.Tracked), Tracked(13, "Backburner", Tracking.Backburner)];

        RecommendationResult result = await RecommendWithTracked(
            new SeedChoice { Shares = [(Appraisal.Favorite, 2), (Appraisal.Love, 0), (Appraisal.Like, 0)] }, tracked, Seed(1, "Best", Appraisal.Favorite));

        List<uint> asked = Asked();
        Assert.Equal(2, result.SeedCount);
        Assert.Contains(1u, asked);
        Assert.Single(asked, x => x is 10 or 11);
        Assert.DoesNotContain(asked, x => x is 12 or 13);
    }

    [Fact]
    public async Task TrackedGamesMakeUpForEveryMissingSeedDownTheLevels()
    {
        Nothing();
        IGameEntry[] tracked = [Tracked(10, "Priority", Tracking.Priority), Tracked(12, "Tracked", Tracking.Tracked), Tracked(13, "Backburner", Tracking.Backburner), Tracked(14, "Other backburner", Tracking.Backburner)];

        RecommendationResult result = await RecommendWithTracked(
            new SeedChoice { Shares = [(Appraisal.Favorite, 3), (Appraisal.Love, 0), (Appraisal.Like, 0)] }, tracked);

        Assert.Equal(3, result.SeedCount);
        List<uint> asked = Asked();
        Assert.Contains(10u, asked);
        Assert.Contains(12u, asked);
        Assert.Single(asked, x => x is 13 or 14);
    }

    [Fact]
    public async Task TrackedGamesAreNotDrawnFromWhenTheAppraisedOnesFillTheSet()
    {
        Nothing();

        RecommendationResult result = await RecommendWithTracked(
            new SeedChoice { Shares = [(Appraisal.Favorite, 2), (Appraisal.Love, 0), (Appraisal.Like, 0)] },
            [Tracked(10, "Priority", Tracking.Priority)],
            [.. Seeds(100, 5, Appraisal.Favorite)]);

        Assert.Equal(2, result.SeedCount);
        Assert.DoesNotContain(Asked(), x => x == 10);
    }

    [Fact]
    public async Task ATrackedSeedWeighsAsItsLevelDoes()
    {
        Similar(10, Game(200, "From priority"));
        Similar(12, Game(201, "From tracked"));
        Similar(13, Game(202, "From backburner"));
        IGameEntry[] tracked = [Tracked(13, "Backburner", Tracking.Backburner), Tracked(10, "Priority", Tracking.Priority), Tracked(12, "Tracked", Tracking.Tracked)];

        RecommendationResult result = await RecommendWithTracked(
            new SeedChoice { Shares = [(Appraisal.Favorite, 3), (Appraisal.Love, 0), (Appraisal.Like, 0)] }, tracked);

        Assert.Equal(["From priority", "From tracked", "From backburner"], result.Games.Select(x => x.Game.Name));
        Assert.Equal(["Priority"], result.Games[0].SimilarTo);
    }

    [Fact]
    public async Task TrackedSeedsAreNotSuggestedAndPassTheFiltersAndTheRemovedAreLeftOut()
    {
        choices.Tags.Choices.Single(x => x.Name == "Action").IncludeCommand.Execute(null);
        Nothing();
        Similar(10, Game(100, "New", 1), Game(11, "Other tracked", 1), Game(10, "Itself", 1));
        IGameEntry[] tracked = [Tracked(10, "Fits", Tracking.Priority, 1), Tracked(11, "Fits too", Tracking.Priority, 1), Tracked(12, "Untagged", Tracking.Priority), Tracked(13, "Removed", Tracking.Priority, 1)];

        RecommendationResult result = await RecommendWithTracked(
            new SeedChoice { Shares = [(Appraisal.Favorite, 4), (Appraisal.Love, 0), (Appraisal.Like, 0)], Removed = new HashSet<uint> { 13 } }, tracked);

        Assert.Equal([10u, 11u], Asked().Order());
        Assert.Equal(["New"], result.Games.Select(x => x.Game.Name));
    }

    [Fact]
    public async Task AppraisedGamesAreNeverDrawnFromAsTrackedOnes()
    {
        Nothing();
        IGameEntry hated = Tracked(10, "Hated", Tracking.Priority);
        hated.Appraisal = Appraisal.Hate;

        RecommendationResult result = await RecommendWithTracked(
            new SeedChoice { Shares = [(Appraisal.Favorite, 2), (Appraisal.Love, 0), (Appraisal.Like, 0)] }, [hated]);

        Assert.Equal(0, result.SeedCount);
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

    private Task<RecommendationResult> RecommendWithTracked(SeedChoice seeds, IGameEntry[] tracked, params IGameEntry[] appraised)
        => recommender.Recommend(appraised, [], tracked, choices, _ => false, "US", seeds, cancellation: TestContext.Current.CancellationToken);

    private IGameEntry Tracked(uint appId, string name, Tracking tracking, params int[] tagIds)
        => new GameEntry(appId, Mock.Of<IGameActions>()) { SavedTracking = tracking, Info = Game(appId, name, tagIds) };

    private Task<RecommendationResult> Recommend(SeedChoice seeds, params IGameEntry[] appraised)
        => recommender.Recommend(appraised, [], [], choices, _ => false, "US", seeds, cancellation: TestContext.Current.CancellationToken);

    private Task<RecommendationResult> Recommend(Func<uint, bool> isExcluded, params IGameEntry[] appraised)
        => recommender.Recommend(appraised, [], [], choices, isExcluded, "US", cancellation: TestContext.Current.CancellationToken);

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
