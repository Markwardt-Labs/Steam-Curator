namespace Markwardt.SteamCurator;

/// <summary>The viewer of a game's screenshots and videos.</summary>
internal sealed partial class MediaGalleryView : UserControl
{
    private readonly DispatcherTimer timer = new() { Interval = TimeSpan.FromMilliseconds(33) };

    // What the video controls, the caption and the thumbnails take below the viewer.
    private readonly double controlsHeight = 150;
    private readonly double minimumViewerHeight = 240;
    private TopLevel? window;

    /// <summary>Initializes a new instance of the <see cref="MediaGalleryView"/> class.</summary>
    public MediaGalleryView()
    {
        InitializeComponent();

        // The strip shows its chosen thumbnail by scrolling itself; the page around it must stay where it is.
        MediaStrip.AddHandler(RequestBringIntoViewEvent, (_, args) => args.Handled = true);
        timer.Tick += (_, _) => (DataContext as IMediaGallery)?.Update();
        DataContextChanged += (_, _) =>
        {
            if (DataContext is IMediaGallery)
            {
                timer.Start();
            }
            else
            {
                timer.Stop();
            }
        };
    }

    /// <summary>
    /// Keeps the viewer low enough that it and what is below it fit in a height, however wide it is, unless that would
    /// make it too small to see.
    /// </summary>
    /// <param name="height">The height there is.</param>
    public void Fit(double height)
        => ViewerBox.MaxHeight = Math.Max(minimumViewerHeight, height - controlsHeight);

    /// <inheritdoc />
    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);

        // Heard at the window before anything else, so that the arrow keys work wherever the focus is. With nothing
        // focused, Avalonia would otherwise spend the first press on focusing something.
        window = TopLevel.GetTopLevel(this);
        window?.AddHandler(KeyDownEvent, OnArrowKey, RoutingStrategies.Tunnel);
    }

    /// <inheritdoc />
    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        window?.RemoveHandler(KeyDownEvent, OnArrowKey);
        window = null;
        timer.Stop();
        base.OnDetachedFromVisualTree(e);
    }

    private void OnArrowKey(object? sender, KeyEventArgs args)
    {
        if (args.Handled || args.KeyModifiers != KeyModifiers.None || !IsEffectivelyVisible || DataContext is not IMediaGallery gallery
            || UsesArrows(args.Source))
        {
            return;
        }

        IRelayCommand? command = args.Key switch
        {
            Key.Left => gallery.PreviousCommand,
            Key.Right => gallery.NextCommand,
            _ => null
        };
        if (command?.CanExecute(null) == true)
        {
            command.Execute(null);
            args.Handled = true;
        }
    }

    private bool UsesArrows(object? source)
        => source is Visual visual && visual.GetSelfAndVisualAncestors().Any(x => x is Slider or TextBox or MenuItem or AppraisalView);
}
