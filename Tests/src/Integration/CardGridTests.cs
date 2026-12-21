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
    public void ACardWithAHeadingStartsARowUnderItAndTheSectionIsSetWellApart()
    {
        (Window window, CardGrid grid) = Show(940, 8, 0, 4, 5);

        // Rows of 0 to 2, 3, 4, 5 to 7: a section starts at 0, at 4 and at 5, and 4 is alone in its row.
        ContentControl[] headers = Headers(grid);
        Assert.Equal(["A", "B", "C"], headers.Select(x => ((SectionHeader)x.Content!).Name));
        Assert.All(headers, x => Assert.Equal(940, x.Bounds.Width));
        Assert.Equal(0, headers[0].Bounds.Y);
        Assert.Equal(headers[0].Bounds.Bottom + 12, grid.Children[0].Bounds.Y, 1.0);
        Assert.Equal(940, grid.Children[2].Bounds.Right, 1.0);
        Assert.Equal(grid.Children[2].Bounds.Bottom + 12, grid.Children[3].Bounds.Y, 1.0);
        Assert.Equal(0, grid.Children[3].Bounds.X);
        Assert.Equal(grid.Children[3].Bounds.Bottom + 32, headers[1].Bounds.Y, 1.0);
        Assert.Equal(headers[1].Bounds.Bottom + 12, grid.Children[4].Bounds.Y, 1.0);
        Assert.Equal(grid.Children[4].Bounds.Bottom + 32, headers[2].Bounds.Y, 1.0);
        Assert.Equal(headers[2].Bounds.Bottom + 12, grid.Children[5].Bounds.Y, 1.0);
        Assert.Equal(0, grid.Children[5].Bounds.X);
        Assert.Equal(grid.Children[5].Bounds.Right + 12, grid.Children[6].Bounds.X, 1.0);
        Assert.Equal(grid.Children[5].Bounds.Bottom, grid.DesiredSize.Height, 1.0);
        window.Close();
    }

    [AvaloniaFact]
    public void NoHeadingsMeansNoHeadersAndTheHeadersGoWhenTheHeadingsDo()
    {
        (Window window, CardGrid grid) = Show(940, 8, 4);
        Assert.Single(Headers(grid));

        CardGrid.SetHeading((Control)grid.Children[4], null);
        window.UpdateLayout();
        Assert.Empty(Headers(grid));
        Assert.Equal(grid.Children[2].Bounds.Bottom + 12, grid.Children[3].Bounds.Y, 1.0);
        Assert.Equal(0, grid.Children[0].Bounds.Y);
        window.Close();
    }

    private static (Window Window, CardGrid Grid) Show(double width, int count, params int[] headed)
    {
        CardGrid grid = new()
        {
            HeadingTemplate = new FuncDataTemplate<SectionHeader>((_, _) => new Border { Height = 24 })
        };
        grid.Children.AddRange(Enumerable.Range(0, count).Select(_ => new Border { Height = 100 }));
        foreach (int index in headed)
        {
            CardGrid.SetHeading((Control)grid.Children[index], new() { Name = ((char)('A' + Array.IndexOf(headed, index))).ToString() });
        }

        Window window = new() { Width = width, Height = 900, Content = grid };
        window.Show();
        window.UpdateLayout();
        return (window, grid);
    }

    private static ContentControl[] Headers(CardGrid grid)
        => [.. grid.GetVisualChildren().Except(grid.Children).OfType<ContentControl>()];

    private static CardGrid Arrange(double width, bool isDetailed)
    {
        CardGrid grid = new() { IsDetailed = isDetailed };
        grid.Children.AddRange(Enumerable.Range(0, 12).Select(_ => new Border { Height = 100 }));
        grid.Measure(new(width, double.PositiveInfinity));
        grid.Arrange(new(0, 0, width, grid.DesiredSize.Height));
        return grid;
    }
}
