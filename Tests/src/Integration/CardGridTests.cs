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

    [AvaloniaFact]
    public void ACardThatStartsASectionStartsARowSetApartByABar()
    {
        CardGrid grid = new() { SeparatorBrush = Brushes.Gray };
        grid.Children.AddRange(Enumerable.Range(0, 8).Select(_ => new Border { Height = 100 }));
        CardGrid.SetStartsSection((Control)grid.Children[4], true);
        CardGrid.SetStartsSection((Control)grid.Children[5], true);
        grid.Measure(new(940, double.PositiveInfinity));
        grid.Arrange(new(0, 0, 940, grid.DesiredSize.Height));

        // Rows of 0 to 2, 3, 4, 5 to 7: a section starts at 4 and at 5, and 4 is alone in its row.
        Assert.Equal(0, grid.Children[3].Bounds.X);
        Assert.Equal(grid.Children[3].Bounds.Bottom + 32, grid.Children[4].Bounds.Y, 1.0);
        Assert.Equal(0, grid.Children[4].Bounds.X);
        Assert.Equal(grid.Children[4].Bounds.Bottom + 32, grid.Children[5].Bounds.Y, 1.0);
        Assert.Equal(0, grid.Children[5].Bounds.X);
        Assert.Equal(grid.Children[5].Bounds.Right + 12, grid.Children[6].Bounds.X, 1.0);
        Assert.Equal(grid.Children[5].Bounds.Bottom, grid.DesiredSize.Height, 1.0);
        Border[] bars = [.. grid.GetVisualChildren().Except(grid.Children).OfType<Border>()];
        Assert.Equal(2, bars.Length);
        Assert.All(bars, x => Assert.Equal(940, x.Bounds.Width));
        Assert.Equal(grid.Children[3].Bounds.Bottom + 16, bars[0].Bounds.Y + (bars[0].Bounds.Height / 2), 1.0);
        Assert.Equal(grid.Children[4].Bounds.Bottom + 16, bars[1].Bounds.Y + (bars[1].Bounds.Height / 2), 1.0);
    }

    [AvaloniaFact]
    public void NoSectionsMeansNoBarsAndTheBarsGoWhenTheSectionsDo()
    {
        CardGrid grid = Arrange(940, true);
        Assert.Empty(grid.GetVisualChildren().Except(grid.Children));

        CardGrid.SetStartsSection((Control)grid.Children[4], true);
        grid.Measure(new(940, double.PositiveInfinity));
        grid.Arrange(new(0, 0, 940, grid.DesiredSize.Height));
        Assert.Single(grid.GetVisualChildren().Except(grid.Children));

        CardGrid.SetStartsSection((Control)grid.Children[4], false);
        grid.Measure(new(940, double.PositiveInfinity));
        grid.Arrange(new(0, 0, 940, grid.DesiredSize.Height));
        Assert.Empty(grid.GetVisualChildren().Except(grid.Children));
        Assert.Equal(grid.Children[2].Bounds.Bottom + 12, grid.Children[3].Bounds.Y, 1.0);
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
