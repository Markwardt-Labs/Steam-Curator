namespace Markwardt.SteamCurator.Tests;

public sealed class DescriptorSuggestionsTests
{
    private readonly TestDescribing test = new();
    private readonly DescriptorSuggestions suggestions;

    public DescriptorSuggestionsTests()
        => suggestions = new(test.Service, new DescriptorRanker(), new ReviewReception());

    [Fact]
    public async Task DescribedGamesAreReorderedAmongTheirOwnPlacesAndBetterOnesAreBroughtIn()
    {
        test.State = new()
        {
            Tree = test.Tree("Gore", "Puzzles"),
            Descriptions = [Game(1, 1), Game(10, 2), Game(12, 1), Game(20, 1), Game(21, 2)]
        };
        await test.Open();
        RecommendationResult result = new() { SeedCount = 1, Seeds = [1], Games = [Suggested(10), Suggested(11), Suggested(12)] };

        IReadOnlyList<Recommendation> arranged = await suggestions.Arrange(result, _ => true, TestContext.Current.CancellationToken);

        Assert.Equal<uint>([12, 11, 20, 10], arranged.Select(x => x.Game.AppId));
        Assert.True(arranged.Single(x => x.Game.AppId == 20).IsFromDescriptors);
    }

    [Fact]
    public async Task GamesThatDoNotPassTheFiltersAreNotBroughtIn()
    {
        test.State = new() { Tree = test.Tree("Gore"), Descriptions = [Game(1, 1), Game(20, 1)] };
        await test.Open();

        IReadOnlyList<Recommendation> arranged = await suggestions.Arrange(
            new() { SeedCount = 1, Seeds = [1], Games = [Suggested(11)] }, x => x.AppId != 20, TestContext.Current.CancellationToken);

        Assert.Equal<uint>([11], arranged.Select(x => x.Game.AppId));
    }

    [Fact]
    public void TheSeedsAndTheFirstSuggestionsAreToBeDescribed()
    {
        IReadOnlyList<uint> wanted = suggestions.Wanted(new() { SeedCount = 1, Seeds = [1], Games = [.. Enumerable.Range(10, 200).Select(x => Suggested((uint)x))] });

        Assert.Equal(201, wanted.Count);
        Assert.Equal(1u, wanted[0]);
    }

    private GameDescription Game(uint appId, int has)
        => new() { AppId = appId, Ratings = new Dictionary<int, DescriptorRating> { [has] = new(DescriptorLevel.Core, 1) } };

    private Recommendation Suggested(uint appId)
        => new() { Game = new() { AppId = appId, Name = $"Game {appId}" }, SimilarTo = [], Score = 1 };
}
