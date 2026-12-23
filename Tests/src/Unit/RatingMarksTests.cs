namespace Markwardt.SteamCurator.Tests;

public sealed class RatingMarksTests
{
    private readonly RatingMarks marks = new("Games|1|y\nGames|2|n\r\nGames|3|y\nOther|4|n\nnot a mark\nGames|x|y\n");

    [Fact]
    public void TellsHowMuchOfTheTopWasWantedAndHowMuchIsNotMarked()
    {
        Assert.Equal(4, marks.Count);
        Assert.Equal((0.5, 1), marks.Top("Games", [1, 9, 2, 3], 3));
        Assert.True(double.IsNaN(marks.Top("Games", [4], 3).Share));
    }

    [Fact]
    public void TellsHowOftenAWantedGameIsAboveAnUnwantedOne()
    {
        Assert.Equal(0.5, marks.Accuracy("Games", [1, 2, 3]));
        Assert.Equal(1, marks.Accuracy("Games", [3, 9, 1, 2]));
    }
}
