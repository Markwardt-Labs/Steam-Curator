namespace Markwardt.SteamCurator;

/// <summary>
/// Shows a formatted description much as the store's page lays it out. It is built in code, since what it holds follows
/// from the description's own structure.
/// </summary>
internal sealed class DescriptionView : UserControl
{
    // The width of the description column of a store page, which its pictures are made for.
    private readonly double storeWidth = 616;
    private readonly double lineHeight = 21;
    private readonly double markerWidth = 32;
    private readonly DispatcherTimer timer = new() { Interval = TimeSpan.FromMilliseconds(33) };
    private bool isAttached;

    /// <summary>Initializes a new instance of the <see cref="DescriptionView"/> class.</summary>
    public DescriptionView()
    {
        HorizontalAlignment = HorizontalAlignment.Left;
        timer.Tick += (_, _) => (DataContext as IDescription)?.Update();
        DataContextChanged += (_, _) => Build();
    }

    /// <inheritdoc />
    protected override Size MeasureOverride(Size availableSize)
    {
        // The whole width whatever the contents, so that what is centered stays in place as pictures arrive.
        double width = Math.Min(storeWidth, availableSize.Width);
        return base.MeasureOverride(availableSize.WithWidth(width)).WithWidth(width);
    }

    /// <inheritdoc />
    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        isAttached = true;
        Watch();
    }

    /// <inheritdoc />
    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        isAttached = false;
        timer.Stop();
        base.OnDetachedFromVisualTree(e);
    }

    private void Build()
    {
        Content = DataContext is IDescription description ? Stack(description, description.Blocks).Control : null;
        Watch();
    }

    // Only clips need looking after.
    private void Watch()
    {
        if (isAttached && DataContext is IDescription description && description.Pictures.Any(x => x.Media.VideoUrl is not null))
        {
            timer.Start();
        }
        else
        {
            timer.Stop();
        }
    }

    // As in a web page, the space between two parts is the larger of what each asks for, and that above the first and
    // below the last belongs to what holds them.
    private (Control Control, double Above, double Below) Stack(IDescription description, IReadOnlyList<DescriptionBlock> blocks)
        => Stack(Parts(description, blocks));

    private (Control Control, double Above, double Below) Stack(IEnumerable<(Control Control, double Above, double Below)> parts)
    {
        StackPanel panel = new();
        double above = 0;
        double below = 0;
        foreach ((Control control, double before, double after) in parts)
        {
            if (panel.Children.Count == 0)
            {
                above = before;
            }
            else
            {
                control.Margin = new(0, Math.Max(below, before), 0, 0);
            }

            below = after;
            panel.Children.Add(control);
        }

        return (panel, above, below);
    }

    private IEnumerable<(Control Control, double Above, double Below)> Parts(IDescription description, IReadOnlyList<DescriptionBlock> blocks)
    {
        for (int i = 0; i < blocks.Count; i++)
        {
            if (blocks[i] is not DescriptionMedia first)
            {
                yield return Part(description, blocks[i]);
                continue;
            }

            List<DescriptionMedia> line = [first];
            while (i + 1 < blocks.Count && blocks[i + 1] is DescriptionMedia { StartsLine: false } next)
            {
                line.Add(next);
                i++;
            }

            yield return (Line(description, line), 0, 0);
        }
    }

    // Pictures on one line stand side by side while there is room.
    private Control Line(IDescription description, List<DescriptionMedia> line)
    {
        if (line is [DescriptionMedia only])
        {
            return new DescriptionPictureView(description.Picture(only));
        }

        WrapPanel panel = new() { HorizontalAlignment = line[0].IsCentered ? HorizontalAlignment.Center : HorizontalAlignment.Left };
        panel.Children.AddRange(line.Select(x => new DescriptionPictureView(description.Picture(x))));
        return panel;
    }

    private (Control Control, double Above, double Below) Part(IDescription description, DescriptionBlock block)
    {
        switch (block)
        {
            case DescriptionText text:
                return (Text(text), text.Heading switch { 1 or 2 => 18, 3 => 12, _ => 0 }, text.Heading == 1 ? 6 : 0);
            case DescriptionBreak gap:
                return (new Border { Height = gap.Lines * lineHeight }, 0, 0);
            case DescriptionGroup { Kind: DescriptionGroupKind.Paragraph } paragraph:
                (Control contents, double above, double below) = Stack(description, paragraph.Blocks);
                contents.MinHeight = 2;
                return (contents, Math.Max(7, above), Math.Max(7, below));
            case DescriptionGroup group:
                return (Boxed(description, group), 8, 8);
            case DescriptionList list:
                (Control items, double first, double last) = Stack(list.Items.Select((x, i) => Item(description, x, list.IsOrdered ? $"{i + 1}." : "•")));
                return (items, Math.Max(10, first), Math.Max(10, last));
            case DescriptionTable table:
                return (Table(description, table), 8, 8);
            default:
                Border rule = new();
                rule.Classes.Add("rule");
                return (rule, 10, 10);
        }
    }

    private SelectableTextBlock Text(DescriptionText text)
    {
        SelectableTextBlock block = new() { TextAlignment = text.IsCentered ? TextAlignment.Center : TextAlignment.Left };
        block.Classes.Add("description");
        if (text.Heading > 0)
        {
            block.Classes.Add($"h{text.Heading}");
        }

        List<Run> spoilers = [];
        InlineCollection inlines = block.Inlines ??= [];
        foreach (DescriptionSpan span in text.Spans)
        {
            if (span.Link is Uri address)
            {
                HyperlinkButton link = new() { Content = new TextBlock { Text = span.Text, TextWrapping = TextWrapping.Wrap }, NavigateUri = address };
                link.Classes.Add("description");
                ToolTip.SetTip(link, address.AbsoluteUri);
                inlines.Add(new InlineUIContainer(link) { BaselineAlignment = BaselineAlignment.TextBottom });
                continue;
            }

            Run run = new(span.Text);
            if (span.Styles.HasFlag(DescriptionStyles.Bold))
            {
                run.FontWeight = text.Heading > 0 ? FontWeight.Medium : FontWeight.Bold;
            }

            if (span.Styles.HasFlag(DescriptionStyles.Italic))
            {
                run.FontStyle = FontStyle.Italic;
            }

            TextDecorationCollection lines = [];
            if (span.Styles.HasFlag(DescriptionStyles.Underline))
            {
                lines.AddRange(TextDecorations.Underline);
            }

            if (span.Styles.HasFlag(DescriptionStyles.Strikethrough))
            {
                lines.AddRange(TextDecorations.Strikethrough);
            }

            if (lines.Count > 0)
            {
                run.TextDecorations = lines;
            }

            if (span.Styles.HasFlag(DescriptionStyles.Spoiler))
            {
                run.Background = Brushes.Black;
                run.Foreground = Brushes.Black;
                spoilers.Add(run);
            }

            inlines.Add(run);
        }

        if (spoilers.Count > 0)
        {
            block.PointerEntered += (_, _) => spoilers.ForEach(x => x.Foreground = Brushes.White);
            block.PointerExited += (_, _) => spoilers.ForEach(x => x.Foreground = Brushes.Black);
        }

        return block;
    }

    private Border Boxed(IDescription description, DescriptionGroup group)
    {
        Control contents = Stack(description, group.Blocks).Control;
        if (group.Author is string author)
        {
            TextBlock heading = new() { Text = $"Originally posted by {author}:", FontSize = 11, FontStyle = FontStyle.Italic };
            contents = new StackPanel { Spacing = 4, Children = { heading, contents } };
        }

        Border box = new() { Child = contents };
        box.Classes.Add(group.Kind == DescriptionGroupKind.Code ? "code" : "quote");
        return box;
    }

    private (Control Control, double Above, double Below) Item(IDescription description, IReadOnlyList<DescriptionBlock> blocks, string marker)
    {
        (Control contents, double above, double below) = Stack(description, blocks);
        TextBlock bullet = new() { Text = marker };
        bullet.Classes.Add("marker");
        Grid.SetColumn(contents, 1);
        Grid item = new() { ColumnDefinitions = { new(markerWidth, GridUnitType.Pixel), new(1, GridUnitType.Star) }, Children = { bullet, contents } };
        return (item, above, below);
    }

    private Grid Table(IDescription description, DescriptionTable table)
    {
        Grid grid = new();
        for (int column = 0; column < table.Rows.Max(x => x.Count); column++)
        {
            grid.ColumnDefinitions.Add(new(1, GridUnitType.Star));
        }

        for (int row = 0; row < table.Rows.Count; row++)
        {
            grid.RowDefinitions.Add(new(GridLength.Auto));
            for (int column = 0; column < table.Rows[row].Count; column++)
            {
                DescriptionCell content = table.Rows[row][column];
                Border cell = new() { Child = Stack(description, content.Blocks).Control };
                cell.Classes.Add("cell");
                cell.Classes.Set("header", content.IsHeader);
                Grid.SetRow(cell, row);
                Grid.SetColumn(cell, column);
                grid.Children.Add(cell);
            }
        }

        return grid;
    }
}
