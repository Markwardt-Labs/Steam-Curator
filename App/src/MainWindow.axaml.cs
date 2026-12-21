namespace Markwardt.SteamCurator;

/// <summary>The application's only window.</summary>
internal sealed partial class MainWindow : Window
{
    /// <summary>Initializes a new instance of the <see cref="MainWindow"/> class.</summary>
    public MainWindow()
    {
        InitializeComponent();
        Activated += (_, _) => (DataContext as IMainViewModel)?.Library.Reactivate();
    }
}
