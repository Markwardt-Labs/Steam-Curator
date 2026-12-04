namespace Markwardt.SteamCurator;

/// <summary>
/// Lays out cards in as many equal columns as fit, so that they always fill the width. Cards in a row share the height
/// of the tallest.
/// </summary>
internal sealed class CardGrid : Panel
{
    /// <summary>Defines <see cref="IsDetailed"/>.</summary>
    public static readonly StyledProperty<bool> IsDetailedProperty = AvaloniaProperty.Register<CardGrid, bool>(nameof(IsDetailed), true);

    private readonly double detailedWidth = 300;
    private readonly double posterWidth = 160;
    private readonly double spacing = 12;

    static CardGrid()
    {
        AffectsMeasure<CardGrid>(IsDetailedProperty);
    }

    /// <summary>Gets or sets whether the cards give details, which need wider columns than posters alone.</summary>
    public bool IsDetailed
    {
        get => GetValue(IsDetailedProperty);
        set => SetValue(IsDetailedProperty, value);
    }

    /// <summary>Gets the number of cards side by side, as last laid out.</summary>
    public int ColumnCount { get; private set; }

    /// <summary>Gets how far down the second to last row starts, as last laid out, or zero with fewer than two rows.</summary>
    public double SecondToLastRowTop { get; private set; }

    private double MinimumColumnWidth => IsDetailed ? detailedWidth : posterWidth;

    /// <inheritdoc />
    protected override Size MeasureOverride(Size availableSize)
    {
        double width = double.IsInfinity(availableSize.Width) ? MinimumColumnWidth : availableSize.Width;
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
        double previous = 0;
        double last = 0;
        foreach (Control[] row in Children.Chunk(columns))
        {
            previous = last;
            last = top;
            double height = row.Max(x => x.DesiredSize.Height);
            for (int i = 0; i < row.Length; i++)
            {
                row[i].Arrange(new(i * (columnWidth + spacing), top, columnWidth, height));
            }

            top += height + spacing;
        }

        ColumnCount = columns;
        SecondToLastRowTop = previous;
        return finalSize;
    }

    private (int Count, double Width) Columns(double width)
    {
        int count = Math.Max(1, (int)((width + spacing) / (MinimumColumnWidth + spacing)));
        return (count, Math.Max(0, (width - (spacing * (count - 1))) / count));
    }
}
