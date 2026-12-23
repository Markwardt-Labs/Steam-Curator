namespace Markwardt.SteamCurator.Tests;

public sealed class GameClosenessTests
{
    private readonly TestDescribing test = new();

    [Fact]
    public void DescribedGamesAreComparedByWhatTheyContain()
    {
        GameCloseness closeness = Closeness(Game(1, 1, 2), Game(2, 1, 2), Game(3, 3), Game(4, 1, 3));

        Assert.True(closeness.Between(Entry(1, 7), Entry(2, 8)) >= 1);
        Assert.True(closeness.Between(Entry(1, 7), Entry(3, 7)) < 1);
        Assert.True(closeness.Between(Entry(1), Entry(2)) > closeness.Between(Entry(1), Entry(4)));
    }

    [Fact]
    public void AGameNotDescribedIsComparedByItsTags()
    {
        GameCloseness closeness = Closeness(Game(1, 1));

        Assert.True(closeness.Between(Entry(1, 7, 8), Entry(9, 7, 8)) >= 1);
        Assert.True(closeness.Between(Entry(1, 7, 8), Entry(9, 5, 6)) < 1);
        Assert.Equal(0, closeness.Between(Entry(1), Entry(9)));
    }

    private GameCloseness Closeness(params GameDescription[] descriptions)
        => new(test.Tree("Gore", "Puzzles", "Racing"), descriptions.ToDictionary(x => x.AppId), new TasteProfile([Appraised(100, 1), Appraised(101, 2)], []));

    // Tags are weighed by how rare they are among the games judged, so there must be some.
    private IGameEntry Appraised(uint appId, params int[] tagIds)
    {
        IGameEntry entry = Entry(appId, tagIds);
        entry.Appraisal = Appraisal.Love;
        return entry;
    }

    private GameDescription Game(uint appId, params int[] has)
        => new() { AppId = appId, Ratings = has.ToDictionary(x => x, _ => new DescriptorRating(DescriptorLevel.Core, 1)) };

    private IGameEntry Entry(uint appId, params int[] tagIds)
        => new GameEntry(appId, Mock.Of<IGameActions>()) { Info = new() { AppId = appId, Name = $"Game {appId}", TagIds = tagIds } };
}
