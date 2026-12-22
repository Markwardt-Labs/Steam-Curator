namespace Markwardt.SteamCurator;

/// <summary>Shows where the describing of games is set up and the descriptor tree is looked after.</summary>
internal sealed partial class DescriptorScreenView : UserControl
{
    private IDescriptorScreen? screen;

    /// <summary>Initializes a new instance of the <see cref="DescriptorScreenView"/> class.</summary>
    public DescriptorScreenView()
    {
        InitializeComponent();
        DataContextChanged += (_, _) => Follow(DataContext as IDescriptorScreen);
    }

    private void Follow(IDescriptorScreen? next)
    {
        if (screen is not null)
        {
            screen.Revealed -= Reveal;
        }

        screen = next;
        if (screen is not null)
        {
            screen.Revealed += Reveal;
        }
    }

    // Once the rows just listed have been laid out.
    private void Reveal(DescriptorRow row)
        => Dispatcher.UIThread.Post(() => RowList.ScrollIntoView(row), DispatcherPriority.Background);
}
