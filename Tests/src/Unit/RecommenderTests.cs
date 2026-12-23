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
        store.Setup(x => x.GetGames(It.IsAny<IReadOnlyCollection<uint>>(), It.IsAny<string>(), It.IsAny<CancellationToken>())).ReturnsAsync([]);
        store.Setup(x => x.Search(It.IsAny<StoreSearchQuery>(), It.IsAny<CancellationToken>())).ReturnsAsync(new StoreSearchPage { AppIds = [], Total = 0 });
        recommender = new(store.Object, cache.Object, chance.Object);
    }

    [Fact]
    public async Task EachGroupIsRunWithItsOwnGamesAndFilters()
    {
        Similar(1, Game(100, "Action game", 1), Game(101, "Puzzle game", 2));
        Similar(2, Game(100, "Action game", 1), Game(101, "Puzzle game", 2));
        RecommendationFilters puzzles = new();
        puzzles.Tags.Choose([new() { Id = 2, Name = "Puzzle" }], []);
        List<string> stages = [];
        Mock<IProgress<string>> progress = new();
        progress.Setup(x => x.Report(It.IsAny<string>())).Callback<string>(stages.Add);

        RecommendationResult result = await recommender.Recommend(
            [], [], [],
            new()
            {
                Groups =
                [
                    new() { Added = [Seed(1, "One", Appraisal.Favorite)], Filter = GameFilter.From(choices) },
                    new() { Added = [Seed(2, "Two", Appraisal.Favorite)], Filter = GameFilter.From(choices, puzzles) }
                ]
            },
            new(), new Dictionary<uint, GameDescription>(), _ => false, "US", progress.Object, TestContext.Current.CancellationToken);

        Assert.Equal(["Action game", "Puzzle game"], result.Groups[0].Games.Select(x => x.Game.Name));
        Assert.Equal(["Puzzle game"], result.Groups[1].Games.Select(x => x.Game.Name));
        Assert.Equal([1u], result.Groups[0].Seeds);
        Assert.Equal([2u], result.Groups[1].Added);
        Assert.Equal([1u, 2u], result.Seeds);
        Assert.Equal(["Finding games for group 1 of 2...", "Finding games for group 2 of 2..."], stages);
        store.Verify(x => x.GetSimilar(2, It.Is<IReadOnlyCollection<int>>(t => t.SequenceEqual(new[] { 2 })), It.IsAny<IReadOnlyCollection<int>>(), 200, "US", It.IsAny<CancellationToken>()));
    }

    [Fact]
    public async Task DrawnGamesAreNotNamedNorSuggested()
    {
        Similar(1, Game(2, "Drawn"), Game(100, "New"));
        Similar(2, Game(1, "Also drawn"), Game(101, "Newer"));
        IGameEntry[] appraised = [Seed(1, "A", Appraisal.Love, 1), Seed(2, "B", Appraisal.Love, 1)];

        RecommendationResult result = await Run(new() { Draws = 2 }, appraised);

        Assert.Equal([1u, 2u], result.Seeds.Order());
        Assert.Empty(result.Groups.Single().Added);
        Assert.Equal(["New", "Newer"], result.Groups.Single().Games.Select(x => x.Game.Name).Order());
        Assert.All(result.Groups.Single().Games, x => Assert.Empty(x.SimilarTo));
    }

    [Fact]
    public async Task AGroupWithNothingToGoByAsksNothing()
    {
        RecommendationResult result = await Run(new() { Draws = 5 }, Seed(1, "Liked", Appraisal.Like), Seed(2, "Hated", Appraisal.Hate));

        Assert.Empty(result.Seeds);
        Assert.Empty(result.Groups.Single().Games);
        store.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task AddedGamesAreUsedWhateverTheirAppraisalAndTheFiltersAndAreNotSuggested()
    {
        choices.Tags.Choices.Single(x => x.Name == "Action").IncludeCommand.Execute(null);
        Similar(5, Game(100, "Action game", 1), Game(5, "Untagged", 1));
        IGameEntry untagged = Seed(5, "Untagged", Appraisal.Hate);

        RecommendationResult result = await Run(new() { Added = [untagged], Filter = GameFilter.From(choices) }, untagged);

        Assert.Equal(["Action game"], result.Groups.Single().Games.Select(x => x.Game.Name));
        Assert.Equal(["Untagged"], result.Groups.Single().Games[0].SimilarTo);
    }

    [Fact]
    public async Task WhatIsNotKnownOfAnAddedGameIsReadFirst()
    {
        Similar(5, Game(100, "New", 1));
        store.Setup(x => x.GetGames(It.Is<IReadOnlyCollection<uint>>(ids => ids.SequenceEqual(new uint[] { 5 })), "US", It.IsAny<CancellationToken>()))
            .ReturnsAsync([Game(5, "Added", 1)]);
        IGameEntry added = new GameEntry(5, Mock.Of<IGameActions>());

        RecommendationResult result = await Run(new() { Added = [added] });

        Assert.Equal("Added", added.Info?.Name);
        Assert.Equal([1], result.Groups.Single().SeedTags.Single());
    }

    [Fact]
    public async Task ExcludedAndUnreleasedGamesAreNotSuggested()
    {
        Similar(1, Game(100, "New"), Game(101, "Excluded"), Game(102, "Unreleased") with { IsComingSoon = true }, Game(3, "Disliked"));

        RecommendationResult result = await recommender.Recommend(
            [Seed(3, "Disliked", Appraisal.Dislike)], [], [],
            new() { Groups = [new() { Added = [Seed(1, "Best", Appraisal.Favorite)] }] },
            new(), new Dictionary<uint, GameDescription>(), id => id == 101, "US", cancellation: TestContext.Current.CancellationToken);

        Assert.Equal(["New"], result.Groups.Single().Games.Select(x => x.Game.Name));
    }

    [Fact]
    public async Task SuggestsGamesLikeTheHighestAppraisedFirst()
    {
        Similar(1, Game(100, "From favorite"), Game(101, "Shared"));
        Similar(2, Game(102, "From like"), Game(101, "Shared"));

        RecommendationResult result = await Recommend(Seed(2, "Liked", Appraisal.Like), Seed(1, "Best", Appraisal.Favorite));

        Assert.Equal(["Shared", "From favorite", "From like"], Games(result).Select(x => x.Game.Name));
        Assert.Equal(["Best", "Liked"], Games(result)[0].SimilarTo);
        Assert.Equal(2, result.Seeds.Count);
        Assert.Null(result.Problem);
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
        Assert.Equal(["One favorite", "Three likes", "Two likes"], Games(result).Take(3).Select(x => x.Game.Name));
    }

    [Fact]
    public async Task TheNumberOfMatchesCountsForMoreThanHowCloseTheyAre()
    {
        StoreGame[] filler = Enumerable.Range(1000, 150).Select(x => Game((uint)x, $"Filler {x}")).ToArray();
        Similar(1, [Game(100, "Closest"), .. filler, Game(101, "Far down both")]);
        Similar(2, [.. filler, Game(101, "Far down both")]);

        RecommendationResult result = await Recommend(Seed(1, "A", Appraisal.Like), Seed(2, "B", Appraisal.Like));

        List<string> names = Games(result).Select(x => x.Game.Name).ToList();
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

        Assert.Equal(staysAhead ? "Closest" : "Next", Games(result)[0].Game.Name);
    }

    [Fact]
    public async Task SimilarGamesKeptRecentlyAreNotAskedForAgain()
    {
        Similar(2, Game(101, "From the store"));
        cache.Setup(x => x.Load(1, "US", 200, string.Empty, It.IsAny<CancellationToken>())).ReturnsAsync([Game(100, "From the cache")]);

        RecommendationResult result = await Recommend(Seed(1, "Kept", Appraisal.Like), Seed(2, "Fresh", Appraisal.Like));

        Assert.Equal(["From the cache", "From the store"], Games(result).Select(x => x.Game.Name).Order());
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

        Assert.Equal(["Rarer", "Everywhere"], Games(result).Select(x => x.Game.Name));
    }

    [Fact]
    public async Task NothingIsLoweredUntilSeveralListsAreKept()
    {
        Similar(1, Game(100, "Everywhere"), Game(101, "Rarer"));
        cache.Setup(x => x.Count("US", It.IsAny<CancellationToken>())).ReturnsAsync(new SimilarFrequencies { Lists = 7, Games = new Dictionary<uint, int> { [100] = 7 } });

        RecommendationResult result = await Recommend(Seed(1, "Best", Appraisal.Favorite));

        Assert.Equal(["Everywhere", "Rarer"], Games(result).Select(x => x.Game.Name));
    }

    [Fact]
    public async Task GamesWithTagsLikeThoseOfTheGamesTheUserLikesRankHigher()
    {
        Similar(1, Game(100, "Other tags", 7, 8), Game(101, "Liked tags", 1, 2));

        RecommendationResult result = await Recommend(Seed(1, "Best", Appraisal.Favorite, 1, 2), Seed(2, "Also liked", Appraisal.Hate, 5, 6));

        Assert.Equal(["Liked tags", "Other tags"], Games(result).Select(x => x.Game.Name));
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
            new() { Groups = [new() { Added = [Seed(1, "Best", Appraisal.Favorite, 1, 2)] }] },
            new(),
            new Dictionary<uint, GameDescription>(),
            _ => false,
            "US",
            cancellation: TestContext.Current.CancellationToken);

        Assert.Equal(["Liked tags", "Neutral tags", "Dismissed tags", "Disliked tags"], Games(result).Select(x => x.Game.Name));
    }

    [Fact]
    public async Task TagsThatLikedAndDislikedGamesShareDoNotCountAgainstAGame()
    {
        Similar(1, Game(100, "Shared tags", 1), Game(101, "Unknown tags", 99));

        RecommendationResult result = await Recommend(Seed(1, "Best", Appraisal.Favorite, 1), Seed(2, "Disliked", Appraisal.Dislike, 1));

        Assert.Equal(["Shared tags", "Unknown tags"], Games(result).Select(x => x.Game.Name));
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

        Assert.Equal(staysAhead ? "Closest" : "Next", Games(result)[0].Game.Name);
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

        Assert.Equal(["Many", "Middling", "Few"], Games(result).Select(x => x.Game.Name));
    }

    [Fact]
    public async Task GamesLikeTheSameAppraisedGameAreSpreadOutSoOthersComeEarlier()
    {
        Similar(1, [.. Enumerable.Range(0, 20).Select(x => Game((uint)(100 + x), $"A {x}"))]);
        Similar(2, [.. Enumerable.Range(0, 20).Select(x => Game((uint)(500 + x), $"Filler {x}")), .. Enumerable.Range(0, 5).Select(x => Game((uint)(300 + x), $"B {x}"))]);

        RecommendationResult result = await Recommend(id => id is >= 500 and < 600, Seed(1, "A", Appraisal.Favorite), Seed(2, "B", Appraisal.Favorite));

        List<string> names = Games(result).Select(x => x.Game.Name).ToList();
        Assert.Equal("A 0", names[0]);
        Assert.True(names.IndexOf("B 0") < names.IndexOf("A 19"));
    }

    [Fact]
    public async Task OnlyTheScoreOfAGameIsChangedBySpreadingNotWhichGamesAreSuggested()
    {
        Similar(1, [.. Enumerable.Range(0, 30).Select(x => Game((uint)(100 + x), $"A {x}"))]);

        RecommendationResult result = await Recommend(Seed(1, "A", Appraisal.Favorite));

        Assert.Equal(30, Games(result).Count);
        Assert.Equal(30, Games(result).Select(x => x.Game.AppId).Distinct().Count());
        Assert.Equal(Enumerable.Range(100, 30).Select(x => (uint)x), Games(result).Select(x => x.Game.AppId));
    }

    [Fact]
    public async Task LooksFurtherFromTheBestMatchesForGamesNotYetFound()
    {
        Similar(1, Game(100, "Found"));
        Similar(100, Game(100, "Found"), Game(1, "Seed"), Game(200, "Twice"), Game(201, "Once"), Game(202, "Excluded"), Game(203, "Appraised"));
        Similar(101, Game(200, "Twice"), Game(204, "Unreleased") with { IsComingSoon = true }, Game(205, "Rejected"));
        Fail(102);
        RecommendationResult result = await Recommend(Seed(1, "Best", Appraisal.Favorite));
        result = result with
        {
            Appraisals = new Dictionary<uint, Appraisal> { [203] = Appraisal.Like },
            Groups = [result.Groups[0] with { Rejected = [new(205, [])] }]
        };

        IReadOnlyList<IReadOnlyList<Recommendation>> more = await recommender.Widen(
            result, [[100, 101, 102]], x => x == 202, "US", TestContext.Current.CancellationToken);

        Assert.Equal(["Twice", "Once"], more.Single().Select(x => x.Game.Name));
        Assert.All(more.Single(), x => Assert.True(x.IsFromMatches && x.SimilarTo.Count == 0 && x.Merit > 0));
    }

    [Fact]
    public async Task SomeFailuresStillGiveSuggestions()
    {
        Similar(1, Game(100, "New"));
        Fail(2);

        RecommendationResult result = await Recommend(Seed(1, "Good", Appraisal.Like), Seed(2, "Bad", Appraisal.Like));

        Assert.Single(Games(result));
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

        await Assert.ThrowsAsync<SteamStoreException>(() => Recommend([.. seeds]));

        Assert.Equal(3, store.Invocations.Count);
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

        Assert.Equal(["Good"], Games(result).Select(x => x.Game.Name));
        Assert.Single(result.Seeds);
        store.Verify(x => x.GetSimilar(1, It.IsAny<IReadOnlyCollection<int>>(), It.IsAny<IReadOnlyCollection<int>>(), 500, "US", It.IsAny<CancellationToken>()));
    }

    [Fact]
    public async Task NoMoreGamesAreAskedForWithoutOneOfTheFiltersThatIsSiftedHere()
    {
        Similar(1, Game(100, "Any"));

        await Recommend(Seed(1, "Seed", Appraisal.Favorite));

        store.Verify(x => x.GetSimilar(1, It.IsAny<IReadOnlyCollection<int>>(), It.IsAny<IReadOnlyCollection<int>>(), 200, "US", It.IsAny<CancellationToken>()));
    }

    [Fact]
    public async Task TheStoreIsSearchedForTheMostTellingTagsOfTheAddedGames()
    {
        IGameEntry added = Seed(1, "Added", Appraisal.Favorite, 1, 2, 3);
        Similar(1, Game(100, "Similar", 1));
        Tagged(Game(100, "Similar", 1), Game(200, "Tagged", 1, 2), Game(1, "Added", 1));

        RecommendationResult result = await Run(new() { Added = [added] });

        IReadOnlyList<Recommendation> games = result.Groups.Single().Games;
        Assert.Equal([("Similar", false), ("Tagged", true)], games.Select(x => (x.Game.Name, x.IsFromSearch)).OrderBy(x => x.Name));
        Assert.All(games, x => Assert.Equal(x.IsFromSearch ? 0 : 1, x.SimilarTo.Count == 0 ? 0 : 1));
        store.Verify(x => x.Search(It.Is<StoreSearchQuery>(q => q.IncludedTags.Count == 2 && q.Count == 50), It.IsAny<CancellationToken>()), Times.Exactly(3));
        cache.Verify(x => x.Save(0, "US", 50, It.Is<string>(n => n.StartsWith("search|", StringComparison.Ordinal)), It.IsAny<IReadOnlyList<StoreGame>>(), It.IsAny<CancellationToken>()), Times.Exactly(3));
    }

    [Fact]
    public async Task ASearchThatFailsLeavesTheSimilarGamesWithAWarning()
    {
        Similar(1, Game(100, "Similar", 1));
        store.Setup(x => x.Search(It.IsAny<StoreSearchQuery>(), It.IsAny<CancellationToken>())).ThrowsAsync(new SteamStoreException("Busy."));

        RecommendationResult result = await Run(new() { Added = [Seed(1, "Added", Appraisal.Favorite, 1, 2)] });

        Assert.Equal(["Similar"], result.Groups.Single().Games.Select(x => x.Game.Name));
        Assert.Contains("Busy.", result.Problem, StringComparison.Ordinal);
    }

    [Fact]
    public async Task RejectedGamesAreNotSuggestedAndThoseLikeThemRankLower()
    {
        Similar(1, Game(100, "Like the rejected", 1, 7), Game(101, "Like the added", 1, 2), Game(50, "Rejected", 1, 7));

        RecommendationResult result = await Run(new() { Added = [Seed(1, "Added", Appraisal.Favorite, 1, 2)], Rejected = [Seed(50, "Rejected", Appraisal.Like, 1, 7)] });

        Assert.Equal(["Like the added", "Like the rejected"], result.Groups.Single().Games.Select(x => x.Game.Name));
        Assert.Equal(50u, result.Groups.Single().Rejected.Single().AppId);
    }

    [Fact]
    public async Task GamesForAdultsOnlyRankLowUnlessASeedIsOne()
    {
        StoreGame adult = Game(100, "Adult", 1) with { Traits = GameTraits.Adult };
        Similar(1, adult, Game(101, "Other", 1));
        IGameEntry added = Seed(1, "Added", Appraisal.Favorite, 1);

        Assert.Equal(["Other", "Adult"], Games(await Run(new() { Added = [added] })).Select(x => x.Game.Name));

        added.Info = added.Info! with { Traits = GameTraits.Adult };

        Assert.Equal(["Adult", "Other"], Games(await Run(new() { Added = [added] })).Select(x => x.Game.Name));
    }

    private Task<RecommendationResult> Recommend(params IGameEntry[] appraised)
        => Run(new() { Added = [.. appraised.Where(x => x.Appraisal >= Appraisal.Like)], Filter = GameFilter.From(choices) }, appraised);

    private Task<RecommendationResult> Recommend(Func<uint, bool> isExcluded, params IGameEntry[] appraised)
        => Run(new() { Added = appraised, Filter = GameFilter.From(choices) }, appraised, isExcluded);

    private Task<RecommendationResult> Run(GroupPlan group, params IGameEntry[] appraised)
        => Run(group, appraised, _ => false);

    private Task<RecommendationResult> Run(GroupPlan group, IGameEntry[] appraised, Func<uint, bool> isExcluded)
        => recommender.Recommend(
            appraised, [], [], new() { Groups = [group] }, new(), new Dictionary<uint, GameDescription>(), isExcluded, "US", cancellation: TestContext.Current.CancellationToken);

    private IReadOnlyList<Recommendation> Games(RecommendationResult result)
        => result.Groups.Single().Games;

    private IGameEntry Seed(uint appId, string name, Appraisal appraisal, params int[] tagIds)
        => new GameEntry(appId, Mock.Of<IGameActions>()) { Appraisal = appraisal, Info = Game(appId, name, tagIds) };

    private StoreGame Game(uint appId, string name, params int[] tagIds)
        => new() { AppId = appId, Name = name, TagIds = tagIds };

    private void Similar(uint appId, params StoreGame[] games)
        => Setup(appId).ReturnsAsync(games);

    private void Fail(uint appId)
        => Setup(appId).ThrowsAsync(new SteamStoreException("Busy."));

    // What a search for any tags finds.
    private void Tagged(params StoreGame[] games)
    {
        store.Setup(x => x.Search(It.IsAny<StoreSearchQuery>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new StoreSearchPage { AppIds = games.Select(x => x.AppId).ToList(), Total = games.Length });
        store.Setup(x => x.GetGames(It.IsAny<IReadOnlyCollection<uint>>(), It.IsAny<string>(), It.IsAny<CancellationToken>())).ReturnsAsync(games);
    }

    private ISetup<ISteamStore, Task<IReadOnlyList<StoreGame>>> Setup(uint appId)
        => store.Setup(x => x.GetSimilar(appId, It.IsAny<IReadOnlyCollection<int>>(), It.IsAny<IReadOnlyCollection<int>>(), It.IsAny<int>(), It.IsAny<string>(), It.IsAny<CancellationToken>()));

    private void Verify(uint appId, Times times)
        => store.Verify(x => x.GetSimilar(appId, It.IsAny<IReadOnlyCollection<int>>(), It.IsAny<IReadOnlyCollection<int>>(), It.IsAny<int>(), It.IsAny<string>(), It.IsAny<CancellationToken>()), times);
}
