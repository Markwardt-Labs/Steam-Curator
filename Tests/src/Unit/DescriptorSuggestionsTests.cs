namespace Markwardt.SteamCurator.Tests;

public sealed class DescriptorSuggestionsTests
{
    private readonly TestDescribing test = new();
    private readonly DescriptorSuggestions suggestions;

    public DescriptorSuggestionsTests()
        => suggestions = new(test.Service, new DescriptorRanker(), new ReviewReception());

    [Fact]
    public async Task DescribedGamesAreReorderedAmongTheirOwnPlacesAndThoseThatFitAreBroughtIn()
    {
        await Describe(Game(1, 1), Game(10, 2), Game(12, 1), Game(20, 1), Game(21, 3));

        IReadOnlyList<uint> arranged = await Arrange(Result(Group([1], 10, 11, 12)));

        Assert.Equal<uint>([12, 11, 20, 10], arranged);
    }

    [Fact]
    public async Task OnceNothingIsLeftToDescribeThoseNotDescribedGoLast()
    {
        await Describe(Game(1, 1), Game(10, 2), Game(12, 1));

        IReadOnlyList<uint> arranged = await Arrange(Result(Group([1], 10, 11, 12)), isSettled: true);

        Assert.Equal<uint>([12, 10, 11], arranged);
    }

    [Fact]
    public async Task OnlyGamesAsGoodAsTheBetterHalfOfThoseSuggestedAreBroughtIn()
    {
        // Three suggested match in full, so a game that matches only in part is not as good as the middle one.
        await Describe(Game(1, 1, 2), Game(10, 1, 2), Game(11, 1, 2), Game(12, 1, 2), Game(20, 1, 2), Game(21, 1));

        IReadOnlyList<uint> arranged = await Arrange(Result(Group([1], 10, 11, 12)));

        Assert.Contains(20u, arranged);
        Assert.DoesNotContain(21u, arranged);
    }

    [Fact]
    public async Task AGroupWithNothingSuggestedStillListsWhatFitsIt()
    {
        await Describe(Game(1, 1), Game(20, 1));

        IReadOnlyList<Recommendation> arranged = await suggestions.Arrange(Result(Group([1])), _ => false, false, TestContext.Current.CancellationToken);

        Recommendation found = Assert.Single(arranged);
        Assert.Equal(20u, found.Game.AppId);
        Assert.True(found.IsFromDescriptors);
    }

    [Fact]
    public async Task GamesExcludedOrNotPassingTheGroupsFiltersAreNotBroughtIn()
    {
        await Describe(Game(1, 1), Game(20, 1), Game(21, 1), Game(22, 1));
        GroupResult group = Group([1], 11) with { Filter = new() { ExcludedTags = [5] } };
        test.Store.Setup(x => x.LoadDossiers("user", It.IsAny<IReadOnlyList<uint>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((string _, IReadOnlyList<uint> ids, CancellationToken _) =>
                ids.ToDictionary(x => x, x => new GameDossier { Game = new() { AppId = x, Name = $"Game {x}", TagIds = x == 21 ? [5] : [] } }));

        IReadOnlyList<Recommendation> arranged = await suggestions.Arrange(
            new() { Groups = [group], Appraisals = new Dictionary<uint, Appraisal> { [22] = Appraisal.Like } }, x => x == 20, false, TestContext.Current.CancellationToken);

        Assert.Equal<uint>([11], arranged.Select(x => x.Game.AppId));
    }

    [Fact]
    public async Task NothingIsBroughtInForAGroupWhoseSeedsAreNotDescribed()
    {
        await Describe(Game(20, 1));

        Assert.Equal<uint>([10, 11], await Arrange(Result(Group([1], 10, 11))));
    }

    [Fact]
    public async Task TheGamesAddedAloneSayWhatAGroupWithAnyIsAfter()
    {
        // The two drawn have puzzles, which would outvote the one added were they counted.
        await Describe(Game(1, 1), Game(2, 2), Game(3, 2), Game(10, 2), Game(11, 1));
        GroupResult group = Group([1, 2, 3], 10, 11) with { Added = [1] };

        Assert.Equal<uint>([11, 10], await Arrange(Result(group)));
        Assert.Equal<uint>([10, 11], await Arrange(Result(group with { Added = [] })));
    }

    [Fact]
    public async Task TheGroupsTakeTurnsEachGameOnceAndAGroupThatRunsOutDropsOut()
    {
        await test.Open();

        IReadOnlyList<uint> arranged = await Arrange(Result(Group([1], 10, 11, 12, 13), Group([2], 10, 20), Group([3])));

        Assert.Equal<uint>([10, 20, 11, 12, 13], arranged);
    }

    [Fact]
    public async Task EachGroupIsOrderedByItsOwnSeedsAndKeptByItsOwnDescriptorFilters()
    {
        await Describe(Game(1, 1), Game(2, 2), Game(10, 1), Game(11, 2), Game(12, 1), Game(13, 2));
        GroupResult second = Group([2], 12, 13) with { Filter = new() { ExcludedDescriptors = [1] } };

        IReadOnlyList<uint> arranged = await Arrange(Result(Group([1], 11, 10), second));

        Assert.Equal<uint>([10, 13, 12, 11], arranged);
    }

    [Fact]
    public async Task AGameRejectedFromOneGroupIsListedByNoneAndEachSuggestionSaysWhoseTurnItWas()
    {
        await Describe(Game(1, 1), Game(2, 1), Game(10, 1), Game(20, 1), Game(30, 1));
        GroupResult first = Group([1], 10, 20) with { Rejected = [new(30, []), new(20, [])] };

        IReadOnlyList<Recommendation> arranged = await suggestions.Arrange(Result(first, Group([2], 20, 30, 40)), _ => false, false, TestContext.Current.CancellationToken);

        Assert.Equal<(uint, int)>([(10, 0), (40, 1)], arranged.Select(x => (x.Game.AppId, x.Group)));
        Assert.Equal<uint>([10, 40], suggestions.Interleave(Result(first, Group([2], 20, 30, 40))).Select(x => x.Game.AppId));
    }

    [Fact]
    public void RejectedGamesAndSomeOfThoseFoundBySearchingAreToBeDescribedToo()
    {
        GroupResult group = Group([1], [.. Enumerable.Range(1000, 400).Select(x => (uint)x)]) with { Rejected = [new(7, [])] };
        group = group with { Games = [.. group.Games, new() { Game = new() { AppId = 9, Name = "Searched" }, SimilarTo = [], IsFromSearch = true }] };

        IReadOnlyList<uint> wanted = suggestions.Wanted(Result(group));

        Assert.Equal(303, wanted.Count);
        Assert.Equal<uint>([1, 7], wanted.Take(2));
        Assert.Contains(9u, wanted);
    }

    [Fact]
    public void TheSeedsAndTheFirstSuggestionsOfEachGroupAreToBeDescribed()
    {
        uint[] first = [.. Enumerable.Range(1000, 350).Select(x => (uint)x)];
        uint[] second = [.. Enumerable.Range(2000, 350).Select(x => (uint)x)];

        IReadOnlyList<uint> wanted = suggestions.Wanted(Result(Group([1], first), Group([2], second), Group([])));

        // Each group has its full number, however many groups there are.
        Assert.Equal(602, wanted.Count);
        Assert.Equal<uint>([1, 2, 1000, 2000, 1001, 2001], wanted.Take(6));
        Assert.Contains(1299u, wanted);
        Assert.DoesNotContain(1300u, wanted);
    }

    [Fact]
    public void SomeOfThoseFoundFromTheBestMatchesAreToBeDescribedBesideTheFirst()
    {
        GroupResult group = Group([1], [.. Enumerable.Range(1000, 300).Select(x => (uint)x)]);
        group = group with
        {
            Games = [.. group.Games, .. Enumerable.Range(2000, 150).Select(x => new Recommendation { Game = new() { AppId = (uint)x, Name = $"Game {x}" }, SimilarTo = [], IsFromMatches = true })]
        };

        IReadOnlyList<uint> wanted = suggestions.Wanted(Result(group));

        Assert.Equal(401, wanted.Count);
        Assert.Contains(2099u, wanted);
        Assert.DoesNotContain(2100u, wanted);
    }

    [Fact]
    public async Task TheBestMatchesOfAGroupAreItsFirstDescribedGames()
    {
        await Describe(Game(1, 1), Game(10, 2), Game(11, 1), Game(12, 1), Game(13, 1), Game(14, 1), Game(15, 1), Game(16, 1), Game(2, 3));

        IReadOnlyList<IReadOnlyList<uint>> best = await suggestions.Best(
            Result(Group([1], 9, 10, 11, 13, 14, 15, 16), Group([3], 10)), x => x == 12, TestContext.Current.CancellationToken);

        Assert.Equal(5, best[0].Count);
        Assert.All(best[0], x => Assert.Contains(x, new uint[] { 11, 13, 14, 15, 16 }));
        // Nothing described says what the second group is after.
        Assert.Empty(best[1]);
    }

    private async Task Describe(params GameDescription[] games)
    {
        test.State = new() { Tree = test.Tree("Gore", "Puzzles", "Racing"), Descriptions = games };
        await test.Open();
    }

    private async Task<IReadOnlyList<uint>> Arrange(RecommendationResult result, bool isSettled = false)
        => (await suggestions.Arrange(result, _ => false, isSettled, TestContext.Current.CancellationToken)).Select(x => x.Game.AppId).ToList();

    private RecommendationResult Result(params GroupResult[] groups)
        => new() { Groups = groups };

    private GroupResult Group(uint[] seeds, params uint[] suggested)
        => new() { Seeds = seeds, Games = suggested.Select(x => new Recommendation { Game = new() { AppId = x, Name = $"Game {x}" }, SimilarTo = [], Merit = 1 }).ToList() };

    private GameDescription Game(uint appId, params int[] has)
        => new() { AppId = appId, Ratings = has.ToDictionary(x => x, _ => new DescriptorRating(DescriptorLevel.Core, 1)) };
}
