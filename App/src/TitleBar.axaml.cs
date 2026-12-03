namespace Markwardt.SteamCurator;

/// <summary>Stands in for the system title bar of the window it is placed in.</summary>
internal sealed partial class TitleBar : UserControl
{
    /// <summary>Initializes a new instance of the <see cref="TitleBar"/> class.</summary>
    public TitleBar()
    {
        InitializeComponent();
        Bar.PointerPressed += OnPressed;
        MinimizeButton.Click += (_, _) => Host.WindowState = WindowState.Minimized;
        MaximizeButton.Click += (_, _) => ToggleMaximized();
        CloseButton.Click += (_, _) => Host.Close();
    }

    private Window Host => (Window)TopLevel.GetTopLevel(this)!;

    private void ToggleMaximized()
        => Host.WindowState = Host.WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;

    private void OnPressed(object? sender, PointerPressedEventArgs args)
    {
        if (!args.GetCurrentPoint(this).Properties.IsLeftButtonPressed)
        {
            return;
        }

        if (args.ClickCount == 2)
        {
            ToggleMaximized();
        }
        else
        {
            Host.BeginMoveDrag(args);
        }
    }
}
