namespace Markwardt.SteamCurator;

/// <summary>The dropdown that selects one of a set of named settings, such as a view or a seed, and the buttons that act on it.</summary>
internal sealed partial class ViewBarView : UserControl
{
    /// <summary>Initializes a new instance of the <see cref="ViewBarView"/> class.</summary>
    public ViewBarView()
    {
        InitializeComponent();

        if (ViewButton.Flyout is MenuFlyout menu)
        {
            menu.ItemsSource = offered;
        }
    }

    private readonly ObservableCollection<IViewChoice> offered = [];

    // A menu that is given a different list after it has been opened keeps showing the first one, so it is given one list that is changed in place.
    private void OfferViews(object? sender, EventArgs e)
    {
        offered.Clear();

        if (DataContext is INamedSettings views)
        {
            foreach (IViewChoice choice in views.Choices)
            {
                offered.Add(choice);
            }
        }
    }
}
