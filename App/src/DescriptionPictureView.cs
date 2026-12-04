namespace Markwardt.SteamCurator;

/// <summary>
/// One picture or clip of a description, at its own size or as wide as there is room for. Its place is held while it is
/// still to arrive, and it says when it is on the screen, which is when a clip plays.
/// </summary>
internal sealed class DescriptionPictureView : Decorator
{
    private readonly IDescriptionPicture picture;
    private readonly Image image = new() { Stretch = Stretch.Uniform };
    private Rect viewport;

    /// <summary>Initializes a new instance of the <see cref="DescriptionPictureView"/> class.</summary>
    /// <param name="picture">What to show.</param>
    public DescriptionPictureView(IDescriptionPicture picture)
    {
        this.picture = picture;
        Child = image;
        HorizontalAlignment = picture.Media.IsCentered ? HorizontalAlignment.Center : HorizontalAlignment.Left;
        EffectiveViewportChanged += (_, args) =>
        {
            viewport = args.EffectiveViewport;
            Look();
        };
        SizeChanged += (_, _) => Look();
    }

    /// <inheritdoc />
    protected override Size MeasureOverride(Size availableSize)
    {
        Size natural = picture.Media is { Width: int width, Height: int height } ? new(width, height) : picture.Picture?.Size ?? default;
        double shown = Math.Min(natural.Width, availableSize.Width);
        Size size = natural.Width > 0 ? new(shown, shown * natural.Height / natural.Width) : default;
        image.Measure(size);
        return size;
    }

    /// <inheritdoc />
    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        picture.PropertyChanged += OnChanged;
        Show();
    }

    /// <inheritdoc />
    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        picture.PropertyChanged -= OnChanged;
        picture.IsInView = false;
        image.Source = null;
        base.OnDetachedFromVisualTree(e);
    }

    private void OnChanged(object? sender, PropertyChangedEventArgs args)
        => Show();

    private void Show()
    {
        image.Source = picture.Picture;
        IsVisible = !picture.IsMissing;
        InvalidateMeasure();
    }

    private void Look()
        => picture.IsInView = viewport.Intersects(new(Bounds.Size));
}
