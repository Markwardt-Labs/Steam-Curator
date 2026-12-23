namespace Markwardt.SteamCurator.Tests;

public sealed class BenchmarkGroupsTests
{
    private readonly BenchmarkGroups groups = new();

    [Fact]
    public void GroupsOnlyGamesAlikeEnoughAndEachGameOnce()
    {
        // Games are alike within the same ten, and 30 is like nothing.
        IReadOnlyList<IReadOnlyList<uint>> made = groups.Make([1, 2, 3, 11, 12, 13, 30], (x, y) => x / 10 == y / 10 ? 1 : 0, 0.5, 5, 3, new Random(1));

        Assert.Equal(2, made.Count);
        Assert.All(made, x => Assert.Single(x.Select(y => y / 10).Distinct()));
        Assert.Equal<uint>([1, 2, 3, 11, 12, 13], made.SelectMany(x => x).Order().ToList());
    }

    [Fact]
    public void GamesAreAlikeByTheTagsTheyShare()
    {
        Dictionary<uint, StoreGame> info = new()
        {
            [1] = Game(1, 1, 2),
            [2] = Game(2, 1, 2),
            [3] = Game(3, 1, 3),
            [4] = Game(4, 5)
        };

        Func<uint, uint, double> likeness = groups.ByTags([1, 2, 3, 4], info);

        Assert.Equal(1, likeness(1, 2), 6);
        Assert.InRange(likeness(1, 3), 0.01, 0.99);
        Assert.Equal(0, likeness(1, 4));
    }

    private StoreGame Game(uint appId, params int[] tags)
        => new() { AppId = appId, Name = $"Game {appId}", TagIds = tags };
}
