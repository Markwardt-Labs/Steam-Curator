namespace Markwardt.SteamCurator;

/// <summary>
/// Takes the height that follows from its width, whatever its content, so that a picture still to arrive holds its place.
/// </summary>
internal sealed class RatioBox : Decorator
{
    /// <summary>Defines <see cref="Ratio"/>.</summary>
    public static readonly StyledProperty<double> RatioProperty = AvaloniaProperty.Register<RatioBox, double>(nameof(Ratio), 1);

    static RatioBox()
    {
        AffectsMeasure<RatioBox>(RatioProperty);
    }

    /// <summary>Gets or sets the width divided by the height.</summary>
    public double Ratio
    {
        get => GetValue(RatioProperty);
        set => SetValue(RatioProperty, value);
    }

    /// <inheritdoc />
    protected override Size MeasureOverride(Size availableSize)
    {
        double width = double.IsInfinity(availableSize.Width) ? 0 : availableSize.Width;
        Size size = new(width, width / Ratio);
        Child?.Measure(size);
        return size;
    }

    /// <inheritdoc />
    protected override Size ArrangeOverride(Size finalSize)
    {
        Child?.Arrange(new(finalSize));
        return finalSize;
    }
}
