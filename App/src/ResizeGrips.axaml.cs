namespace Markwardt.SteamCurator;

/// <summary>Lets a window without system decorations be resized by dragging its edges.</summary>
internal sealed partial class ResizeGrips : UserControl
{
    /// <summary>Initializes a new instance of the <see cref="ResizeGrips"/> class.</summary>
    public ResizeGrips()
    {
        InitializeComponent();
        foreach (Border edge in Edges.Children.OfType<Border>())
        {
            edge.PointerPressed += OnPressed;
        }
    }

    private void OnPressed(object? sender, PointerPressedEventArgs args)
    {
        if (sender is Border { Tag: string name } && args.GetCurrentPoint(this).Properties.IsLeftButtonPressed)
        {
            ((Window)TopLevel.GetTopLevel(this)!).BeginResizeDrag(Enum.Parse<WindowEdge>(name), args);
        }
    }
}
