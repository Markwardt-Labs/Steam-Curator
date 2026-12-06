namespace Markwardt.SteamCurator;

/// <summary>One game's information screen.</summary>
internal sealed partial class DetailsView : UserControl
{
    // What lies above the viewer in the page, which is the space around it and some to spare.
    private readonly double topGap = 20;

    /// <summary>Initializes a new instance of the <see cref="DetailsView"/> class.</summary>
    public DetailsView()
    {
        InitializeComponent();
        Scroller.SizeChanged += (_, args) => Gallery.Fit(args.NewSize.Height - topGap);

        // The screen is kept for the next game rather than made anew, and would otherwise stay as the last was left.
        DataContextChanged += (_, _) => Scroller.Offset = default;
    }

    private async void OpenStorePage(object? sender, RoutedEventArgs args)
    {
        if (DataContext is IGameDetails details && TopLevel.GetTopLevel(this) is TopLevel window)
        {
            await window.Launcher.LaunchUriAsync(details.StoreUrl);
        }
    }
}
