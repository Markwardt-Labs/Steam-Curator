namespace Markwardt.SteamCurator;

/// <summary>
/// Lays out cards in equal columns. Detailed cards take as many as fit and always fill the width. Posters are half as
/// big again as columns of their own narrower minimum would be if they filled it, and so are centered in what they
/// leave. Cards in a row share the height of the tallest. A card with a heading starts a row of its own, under the
/// heading, which spans the width and is set well apart from the rows before it.
/// </summary>
internal sealed class CardGrid : Panel
{
    /// <summary>Defines <see cref="IsDetailed"/>.</summary>
    public static readonly StyledProperty<bool> IsDetailedProperty = AvaloniaProperty.Register<CardGrid, bool>(nameof(IsDetailed), true);

    /// <summary>Defines <see cref="HeadingTemplate"/>.</summary>
    public static readonly StyledProperty<IDataTemplate?> HeadingTemplateProperty = AvaloniaProperty.Register<CardGrid, IDataTemplate?>(nameof(HeadingTemplate));

    /// <summary>Defines the attached property of a card that starts a section, which is the section's header.</summary>
    public static readonly AttachedProperty<SectionHeader?> HeadingProperty = AvaloniaProperty.RegisterAttached<CardGrid, Control, SectionHeader?>("Heading");

    private readonly double detailedWidth = 300;
    private readonly double posterWidth = 160;
    private readonly double posterScale = 1.5;
    private readonly double spacing = 12;
    private readonly double sectionSpacing = 32;
    private readonly List<ContentControl> headings = [];

    static CardGrid()
    {
        AffectsMeasure<CardGrid>(IsDetailedProperty, HeadingTemplateProperty);
        HeadingProperty.Changed.AddClassHandler<Control>((control, _) => (control.GetVisualParent() as CardGrid)?.InvalidateMeasure());
    }

    /// <summary>Gets or sets what draws the header of a section.</summary>
    public IDataTemplate? HeadingTemplate
    {
        get => GetValue(HeadingTemplateProperty);
        set => SetValue(HeadingTemplateProperty, value);
    }

    /// <summary>Gets what heads the section a card starts.</summary>
    /// <param name="card">The card.</param>
    /// <returns>The header, or null if the card starts no section.</returns>
    public static SectionHeader? GetHeading(Control card)
        => card.GetValue(HeadingProperty);

    /// <summary>Sets what heads the section a card starts.</summary>
    /// <param name="card">The card.</param>
    /// <param name="value">The header, or null if the card starts no section.</param>
    public static void SetHeading(Control card, SectionHeader? value)
        => card.SetValue(HeadingProperty, value);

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
        List<(Control[] Cards, SectionHeader? Heading)> rows = Rows(columns);
        Head(rows.Select(x => x.Heading).OfType<SectionHeader>().ToList());
        double height = 0;
        int next = 0;
        foreach ((Control[] row, SectionHeader? heading) in rows)
        {
            height += Gap(height, heading);
            if (heading is not null)
            {
                ContentControl header = headings[next++];
                header.Measure(new(width, double.PositiveInfinity));
                height += header.DesiredSize.Height + spacing;
            }

            foreach (Control card in row)
            {
                card.Measure(new(columnWidth, double.PositiveInfinity));
            }

            height += row.Max(x => x.DesiredSize.Height);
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
        int next = 0;
        foreach ((Control[] row, SectionHeader? heading) in Rows(columns))
        {
            top += Gap(top, heading);
            if (heading is not null)
            {
                ContentControl header = headings[next++];
                header.Arrange(new(0, top, finalSize.Width, header.DesiredSize.Height));
                top += header.DesiredSize.Height + spacing;
            }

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
        return finalSize;
    }

    // The headers are visuals of the grid alone, after the cards, which the panel keeps at the positions of its children. They are
    // logical children of it too, so that they find the grid's resources and styles.
    private void Head(List<SectionHeader> wanted)
    {
        while (headings.Count < wanted.Count)
        {
            ContentControl header = new() { IsHitTestVisible = false };
            headings.Add(header);
            VisualChildren.Add(header);
            ((ISetLogicalParent)header).SetParent(this);
        }

        while (headings.Count > wanted.Count)
        {
            ContentControl header = headings[^1];
            ((ISetLogicalParent)header).SetParent(null);
            VisualChildren.Remove(header);
            headings.RemoveAt(headings.Count - 1);
        }

        for (int i = 0; i < headings.Count; i++)
        {
            headings[i].ContentTemplate = HeadingTemplate;
            headings[i].Content = wanted[i];
        }
    }

    // Nothing comes before the first row, and a section is set well apart from the rows before it.
    private double Gap(double top, SectionHeader? heading)
        => top == 0 ? 0 : heading is not null ? sectionSpacing : spacing;

    // Cards fill a row, which a card that starts a section leaves unfinished.
    private List<(Control[] Cards, SectionHeader? Heading)> Rows(int columns)
    {
        List<(Control[] Cards, SectionHeader? Heading)> rows = [];
        List<Control> row = [];
        SectionHeader? heading = null;
        foreach (Control card in Children)
        {
            SectionHeader? starts = GetHeading(card);
            if (row.Count > 0 && (row.Count == columns || starts is not null))
            {
                rows.Add(([.. row], heading));
                row.Clear();
            }

            if (row.Count == 0)
            {
                heading = starts;
            }

            row.Add(card);
        }

        if (row.Count > 0)
        {
            rows.Add(([.. row], heading));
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
