namespace Markwardt.SteamCurator;

/// <summary>The grid of one page of games.</summary>
internal sealed partial class CardPageView : UserControl
{
    /// <summary>Initializes a new instance of the <see cref="CardPageView"/> class.</summary>
    public CardPageView()
    {
        InitializeComponent();

        // New cards mean another page, which is read from its start.
        CardList.PropertyChanged += (_, args) =>
        {
            if (args.Property == ItemsControl.ItemsSourceProperty)
            {
                CardScroller.Offset = default;
            }
        };
    }
}
