namespace Markwardt.SteamCurator.Tests;

public sealed class TagLikenessTests
{
    private readonly TagLikeness likeness = new();

    [Fact]
    public void GamesSharingRarerTagsWithTheSeedsAreMoreAlike()
    {
        // Tag 1 is on every game, so sharing it says little, while tag 3 is on one.
        IReadOnlyList<double> alike = likeness.Measure([[1, 2], [1, 3], [1], [4]], [[1, 3]]);

        Assert.Equal(1, alike[1]);
        Assert.True(alike[0] < alike[1]);
        Assert.True(alike[2] > alike[0]);
        Assert.Equal(0, alike[3]);
    }

    [Fact]
    public void OnlyTheTwoMostAlikeSeedsCount()
    {
        IReadOnlyList<double> alike = likeness.Measure([[1], [1, 2, 3], [7]], [[1], [1], [9]]);

        Assert.Equal(1, alike[0]);
        Assert.True(alike[1] < 1);
    }

    [Fact]
    public void WithNothingToGoByEveryGameIsAsAlikeAsAnother()
    {
        Assert.Equal([1, 1], likeness.Measure([[1], [2]], []));
        Assert.Equal([1], likeness.Measure([[1]], [[2]]));
        Assert.Empty(likeness.Measure([], [[1]]));
    }
}
