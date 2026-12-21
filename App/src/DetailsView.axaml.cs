namespace Markwardt.SteamCurator;

/// <summary>One game's information screen.</summary>
internal sealed partial class DetailsView : UserControl
{
    // What lies above the viewer in the page, which is the space around it and some to spare.
    private readonly double topGap = 20;
    private IGameDetails? details;

    /// <summary>Initializes a new instance of the <see cref="DetailsView"/> class.</summary>
    public DetailsView()
    {
        InitializeComponent();
        Scroller.SizeChanged += (_, args) => Gallery.Fit(args.NewSize.Height - topGap);

        // The screen is kept for the next game rather than made anew, and would otherwise stay as the last was left.
        DataContextChanged += (_, _) =>
        {
            if (details is not null)
            {
                details.PropertyChanged -= ShowFromTop;
                details.Reviews.Turned -= ShowReviewsStart;
            }

            Scroller.Offset = default;
            details = DataContext as IGameDetails;
            if (details is not null)
            {
                details.PropertyChanged += ShowFromTop;
                details.Reviews.Turned += ShowReviewsStart;
            }
        };
    }

    // Each tab is read from its start.
    private void ShowFromTop(object? sender, PropertyChangedEventArgs args)
    {
        if (args.PropertyName == nameof(IGameDetails.IsDetailsShown))
        {
            Scroller.Offset = default;
        }
    }

    // A new page of reviews is read from its start, which the pager below it has usually scrolled past.
    private void ShowReviewsStart()
        => PositiveColumn.FindControl<TextBlock>("ColumnHeading")!.BringIntoView();

    private async void OpenStorePage(object? sender, RoutedEventArgs args)
    {
        if (DataContext is IGameDetails current && TopLevel.GetTopLevel(this) is TopLevel window)
        {
            if (await window.Launcher.LaunchUriAsync(current.StoreUrl))
            {
                current.StoreOpened();
            }
        }
    }
}
