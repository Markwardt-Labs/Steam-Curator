namespace Markwardt.SteamCurator.Tests;

public sealed class CardGridTests
{
    [AvaloniaTheory]
    [InlineData(940, 3, 305)]
    [InlineData(1660, 5, 322)]
    public void DetailedCardsFillTheWidth(double width, int columns, double cardWidth)
    {
        CardGrid grid = Arrange(width, true);

        Assert.Equal(columns, grid.ColumnCount);
        Assert.Equal(0, grid.Children[0].Bounds.X);
        Assert.Equal(cardWidth, grid.Children[0].Bounds.Width, 1.0);
        Assert.Equal(width, grid.Children[columns - 1].Bounds.Right, 1.0);
    }

    // Half as big again as the 5, 9 and 4 posters that would fill these widths: 178.4, 173.8 and 175.5 wide.
    [AvaloniaTheory]
    [InlineData(940, 3, 267.6)]
    [InlineData(1660, 6, 260.7)]
    [InlineData(738, 2, 263.25)]
    public void PostersAreHalfAsBigAgainAsThoseThatWouldFillTheWidthAndAreCentered(double width, int columns, double posterWidth)
    {
        CardGrid grid = Arrange(width, false);

        Assert.Equal(columns, grid.ColumnCount);
        Assert.All(grid.Children, x => Assert.Equal(posterWidth, x.Bounds.Width, 1.0));
        Assert.Equal(grid.Children[0].Bounds.X, width - grid.Children[columns - 1].Bounds.Right, 1.0);
        Assert.Equal(grid.Children[0].Bounds.Right + 12, grid.Children[1].Bounds.X, 1.0);
        Assert.Equal(grid.Children[0].Bounds.X, grid.Children[columns].Bounds.X);
    }

    private static CardGrid Arrange(double width, bool isDetailed)
    {
        CardGrid grid = new() { IsDetailed = isDetailed };
        grid.Children.AddRange(Enumerable.Range(0, 12).Select(_ => new Border { Height = 100 }));
        grid.Measure(new(width, double.PositiveInfinity));
        grid.Arrange(new(0, 0, width, grid.DesiredSize.Height));
        return grid;
    }
}
