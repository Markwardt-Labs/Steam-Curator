namespace Markwardt.SteamCurator;

/// <summary>The games, their filters and a game's information screen.</summary>
internal sealed partial class LibraryView : UserControl
{
    private readonly double sidebarStep = 5;

    /// <summary>Initializes a new instance of the <see cref="LibraryView"/> class.</summary>
    public LibraryView()
    {
        InitializeComponent();
        SidebarGrip.DragDelta += (_, args) => ResizeSidebar(args.Vector.X);
    }

    // Whole steps from the narrowest keep the sidebar's five view buttons exactly as wide as each other.
    private void ResizeSidebar(double change)
        => SidebarContent.Width = Math.Clamp(
            SidebarContent.MinWidth + (Math.Round((SidebarContent.Width + change - SidebarContent.MinWidth) / sidebarStep) * sidebarStep),
            SidebarContent.MinWidth,
            SidebarContent.MaxWidth);
}
