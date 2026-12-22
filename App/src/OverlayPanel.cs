namespace Markwardt.SteamCurator;

/// <summary>
/// Takes the size of its first child and gives the others that much, so that what lies over a picture never makes room for itself.
/// </summary>
internal sealed class OverlayPanel : Panel
{
    /// <inheritdoc />
    protected override Size MeasureOverride(Size availableSize)
    {
        if (Children.Count == 0)
        {
            return default;
        }

        Children[0].Measure(availableSize);
        Size size = Children[0].DesiredSize;
        foreach (Control child in Children.Skip(1))
        {
            child.Measure(size);
        }

        return size;
    }

    /// <inheritdoc />
    protected override Size ArrangeOverride(Size finalSize)
    {
        foreach (Control child in Children)
        {
            child.Arrange(new(finalSize));
        }

        return finalSize;
    }
}
