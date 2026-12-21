namespace Markwardt.SteamCurator;

/// <summary>
/// Lays out cards in equal columns. Detailed cards take as many as fit and always fill the width. Posters are half as
/// big again as columns of their own narrower minimum would be if they filled it, and so are centered in what they
/// leave. Cards in a row share the height of the tallest.
/// </summary>
internal sealed class CardGrid : Panel
{
    /// <summary>Defines <see cref="IsDetailed"/>.</summary>
    public static readonly StyledProperty<bool> IsDetailedProperty = AvaloniaProperty.Register<CardGrid, bool>(nameof(IsDetailed), true);

    private readonly double detailedWidth = 300;
    private readonly double posterWidth = 160;
    private readonly double posterScale = 1.5;
    private readonly double spacing = 12;
    private readonly double sectionSpacing = 32;
    private readonly double separatorThickness = 2;
    private readonly List<Border> bars = [];

    /// <summary>Defines the attached property of a card that is the first of a section, which starts a row set apart by a bar.</summary>
    public static readonly AttachedProperty<bool> StartsSectionProperty = AvaloniaProperty.RegisterAttached<CardGrid, Control, bool>("StartsSection");

    /// <summary>Defines <see cref="SeparatorBrush"/>.</summary>
    public static readonly StyledProperty<IBrush?> SeparatorBrushProperty = AvaloniaProperty.Register<CardGrid, IBrush?>(nameof(SeparatorBrush));

    static CardGrid()
    {
        AffectsMeasure<CardGrid>(IsDetailedProperty);
        AffectsArrange<CardGrid>(SeparatorBrushProperty);
        StartsSectionProperty.Changed.AddClassHandler<Control>((control, _) => (control.GetVisualParent() as CardGrid)?.InvalidateMeasure());
    }

    /// <summary>Gets or sets the colour of the bars between sections.</summary>
    public IBrush? SeparatorBrush
    {
        get => GetValue(SeparatorBrushProperty);
        set => SetValue(SeparatorBrushProperty, value);
    }

    /// <summary>Gets whether a card is the first of a section.</summary>
    /// <param name="card">The card.</param>
    /// <returns>Whether it starts a row of its own, set apart from those before it.</returns>
    public static bool GetStartsSection(Control card)
        => card.GetValue(StartsSectionProperty);

    /// <summary>Sets whether a card is the first of a section.</summary>
    /// <param name="card">The card.</param>
    /// <param name="value">Whether it is.</param>
    public static void SetStartsSection(Control card, bool value)
        => card.SetValue(StartsSectionProperty, value);

    /// <summary>Gets or sets whether the cards give details, rather than being posters alone.</summary>
    public bool IsDetailed
    {
        get => GetValue(IsDetailedProperty);
        set => SetValue(IsDetailedProperty, value);
    }

    /// <summary>Gets the number of cards side by side, as last laid out.</summary>
    public int ColumnCount { get; private set; }

    /// <summary>Gets how far down the second to last row starts, as last laid out, or zero with fewer than two rows.</summary>
    public double SecondToLastRowTop { get; private set; }

    /// <inheritdoc />
    protected override Size MeasureOverride(Size availableSize)
    {
        double width = double.IsInfinity(availableSize.Width) ? detailedWidth : availableSize.Width;
        (int columns, double columnWidth, double _) = Columns(width);
        double height = 0;
        foreach ((Control[] row, bool startsSection) in Rows(columns))
        {
            foreach (Control card in row)
            {
                card.Measure(new(columnWidth, double.PositiveInfinity));
            }

            height += Gap(height, startsSection) + row.Max(x => x.DesiredSize.Height);
        }

        return new(width, height);
    }

    /// <inheritdoc />
    protected override Size ArrangeOverride(Size finalSize)
    {
        (int columns, double columnWidth, double left) = Columns(finalSize.Width);
        double top = 0;
        double previous = 0;
        double last = 0;
        List<double> lines = [];
        foreach ((Control[] row, bool startsSection) in Rows(columns))
        {
            double gap = Gap(top, startsSection);
            if (top > 0 && startsSection)
            {
                lines.Add(top + (gap / 2));
            }

            top += gap;
            previous = last;
            last = top;
            double height = row.Max(x => x.DesiredSize.Height);
            for (int i = 0; i < row.Length; i++)
            {
                row[i].Arrange(new(left + (i * (columnWidth + spacing)), top, columnWidth, height));
            }

            top += height;
        }

        ColumnCount = columns;
        SecondToLastRowTop = previous;
        Separate(lines, finalSize.Width);
        return finalSize;
    }

    // The bars are visuals of the grid alone, after the cards, which the panel keeps at the positions of its children.
    private void Separate(List<double> lines, double width)
    {
        while (bars.Count < lines.Count)
        {
            Border bar = new() { IsHitTestVisible = false, Height = separatorThickness };
            bars.Add(bar);
            VisualChildren.Add(bar);
        }

        while (bars.Count > lines.Count)
        {
            VisualChildren.Remove(bars[^1]);
            bars.RemoveAt(bars.Count - 1);
        }

        for (int i = 0; i < bars.Count; i++)
        {
            bars[i].Background = SeparatorBrush;
            bars[i].Measure(new(width, separatorThickness));
            bars[i].Arrange(new(0, lines[i] - (separatorThickness / 2), width, separatorThickness));
        }
    }

    // Nothing comes before the first row, and a row that starts a section is set well apart from the one before it.
    private double Gap(double top, bool startsSection)
        => top == 0 ? 0 : startsSection ? sectionSpacing : spacing;

    // Cards fill a row, which a card that starts a section leaves unfinished.
    private List<(Control[] Cards, bool StartsSection)> Rows(int columns)
    {
        List<(Control[] Cards, bool StartsSection)> rows = [];
        List<Control> row = [];
        bool startsSection = false;
        foreach (Control card in Children)
        {
            bool starts = GetStartsSection(card);
            if (row.Count > 0 && (row.Count == columns || starts))
            {
                rows.Add(([.. row], startsSection));
                row.Clear();
            }

            if (row.Count == 0)
            {
                startsSection = starts;
            }

            row.Add(card);
        }

        if (row.Count > 0)
        {
            rows.Add(([.. row], startsSection));
        }

        return rows;
    }

    private (int Count, double Width, double Left) Columns(double width)
    {
        int count = Fitting(width, IsDetailed ? detailedWidth : posterWidth);
        double columnWidth = Math.Max(0, (width - (spacing * (count - 1))) / count);
        if (IsDetailed)
        {
            return (count, columnWidth, 0);
        }

        double scaled = Math.Min(width, columnWidth * posterScale);
        int fitting = Fitting(width, scaled);
        return (fitting, scaled, Math.Max(0, (width - (fitting * scaled) - (spacing * (fitting - 1))) / 2));
    }

    private int Fitting(double width, double columnWidth)
        => Math.Max(1, (int)((width + spacing) / (columnWidth + spacing)));
}
