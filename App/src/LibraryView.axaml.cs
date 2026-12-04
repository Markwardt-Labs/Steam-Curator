namespace Markwardt.SteamCurator;

/// <summary>The games, their filters and a game's information screen.</summary>
internal sealed partial class LibraryView : UserControl
{
    private readonly double sidebarStep = 4;

    /// <summary>Initializes a new instance of the <see cref="LibraryView"/> class.</summary>
    public LibraryView()
    {
        InitializeComponent();
        SidebarGrip.DragDelta += (_, args) => ResizeSidebar(args.Vector.X);
    }

    // Whole steps keep the sidebar's four view buttons exactly as wide as each other.
    private void ResizeSidebar(double change)
        => SidebarContent.Width = Math.Clamp(
            Math.Round((SidebarContent.Width + change) / sidebarStep) * sidebarStep, SidebarContent.MinWidth, SidebarContent.MaxWidth);
}
