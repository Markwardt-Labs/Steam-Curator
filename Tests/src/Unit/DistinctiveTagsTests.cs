namespace Markwardt.SteamCurator.Tests;

public sealed class DistinctiveTagsTests
{
    private readonly DistinctiveTags tags = new();

    // Tag 1 is on every game, and the others on few.
    private readonly IReadOnlyList<int>[] all = [[1, 2], [1, 3], [1], [1], [1], [1], [1], [1]];

    [Fact]
    public void RarerTagsAreMoreTelling()
        => Assert.Equal([2, 1], tags.Pick([[1, 2]], all, 3));

    [Fact]
    public void TagsFewOfTheGamesHaveAreLeftOut()
        => Assert.DoesNotContain(3, tags.Pick([[1, 2], [1, 2], [1, 3]], all, 3));

    [Fact]
    public void NoMoreThanAskedForAreGiven()
        => Assert.Equal([2], tags.Pick([[1, 2, 3]], all.Append([4]).ToList(), 1));

    [Fact]
    public void GamesWithoutTagsSayNothing()
        => Assert.Empty(tags.Pick([[]], all, 3));
}
