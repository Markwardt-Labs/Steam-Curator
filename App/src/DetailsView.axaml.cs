namespace Markwardt.SteamCurator;

/// <summary>One game's information screen.</summary>
internal sealed partial class DetailsView : UserControl
{
    // What the title and the space around it take above the viewer.
    private readonly double headerHeight = 76;

    /// <summary>Initializes a new instance of the <see cref="DetailsView"/> class.</summary>
    public DetailsView()
    {
        InitializeComponent();
        Scroller.SizeChanged += (_, args) => Gallery.Fit(args.NewSize.Height - headerHeight);
    }
}
