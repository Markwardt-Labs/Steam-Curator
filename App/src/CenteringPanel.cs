namespace Markwardt.SteamCurator;

/// <summary>
/// Lays three children out in a row: the first at the start, the last at the end and the second in the middle of the
/// whole width. Where one of the others reaches into the middle, the second is moved aside and then narrowed, so that
/// they never overlap. The first is given no more than what the last leaves it, less a little kept for the second.
/// </summary>
internal sealed class CenteringPanel : Panel
{
    private readonly double middleReserve = 100;

    /// <inheritdoc />
    protected override Size MeasureOverride(Size availableSize)
    {
        Size unbounded = new(double.PositiveInfinity, availableSize.Height);
        Children[1].Measure(unbounded);
        Children[2].Measure(unbounded);
        double reserved = Children[2].DesiredSize.Width + Math.Min(Children[1].DesiredSize.Width, middleReserve);
        Children[0].Measure(new(Math.Max(0, availableSize.Width - reserved), availableSize.Height));
        double sides = Children[0].DesiredSize.Width + Children[2].DesiredSize.Width;
        Children[1].Measure(new(Math.Max(0, availableSize.Width - sides), availableSize.Height));
        return new(sides + Children[1].DesiredSize.Width, Children.Max(x => x.DesiredSize.Height));
    }

    /// <inheritdoc />
    protected override Size ArrangeOverride(Size finalSize)
    {
        double start = Children[0].DesiredSize.Width;
        double end = Children[2].DesiredSize.Width;
        double middle = Math.Min(Children[1].DesiredSize.Width, Math.Max(0, finalSize.Width - start - end));
        double left = Math.Max(start, Math.Min((finalSize.Width - middle) / 2, finalSize.Width - end - middle));
        Children[0].Arrange(new(0, 0, start, finalSize.Height));
        Children[1].Arrange(new(left, 0, middle, finalSize.Height));
        Children[2].Arrange(new(finalSize.Width - end, 0, end, finalSize.Height));
        return finalSize;
    }
}
