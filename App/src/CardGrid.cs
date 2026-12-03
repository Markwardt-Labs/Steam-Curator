namespace Markwardt.SteamCurator;

/// <summary>
/// Lays out cards in as many equal columns as fit, so that they always fill the width. Cards in a row share the height
/// of the tallest.
/// </summary>
internal sealed class CardGrid : Panel
{
    private readonly double minimumColumnWidth = 300;
    private readonly double spacing = 12;

    /// <inheritdoc />
    protected override Size MeasureOverride(Size availableSize)
    {
        double width = double.IsInfinity(availableSize.Width) ? minimumColumnWidth : availableSize.Width;
        (int columns, double columnWidth) = Columns(width);
        double height = 0;
        foreach (Control[] row in Children.Chunk(columns))
        {
            foreach (Control card in row)
            {
                card.Measure(new(columnWidth, double.PositiveInfinity));
            }

            height += row.Max(x => x.DesiredSize.Height) + spacing;
        }

        return new(width, Math.Max(0, height - spacing));
    }

    /// <inheritdoc />
    protected override Size ArrangeOverride(Size finalSize)
    {
        (int columns, double columnWidth) = Columns(finalSize.Width);
        double top = 0;
        foreach (Control[] row in Children.Chunk(columns))
        {
            double height = row.Max(x => x.DesiredSize.Height);
            for (int i = 0; i < row.Length; i++)
            {
                row[i].Arrange(new(i * (columnWidth + spacing), top, columnWidth, height));
            }

            top += height + spacing;
        }

        return finalSize;
    }

    private (int Count, double Width) Columns(double width)
    {
        int count = Math.Max(1, (int)((width + spacing) / (minimumColumnWidth + spacing)));
        return (count, Math.Max(0, (width - (spacing * (count - 1))) / count));
    }
}
