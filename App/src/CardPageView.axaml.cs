namespace Markwardt.SteamCurator;

/// <summary>The grid of games, which asks for more of them as its end is scrolled to.</summary>
internal sealed partial class CardPageView : UserControl
{
    private bool isLookPending;

    /// <summary>Initializes a new instance of the <see cref="CardPageView"/> class.</summary>
    public CardPageView()
    {
        InitializeComponent();

        // New cards mean another list, which is read from its start.
        CardList.PropertyChanged += (_, args) =>
        {
            if (args.Property == ItemsControl.ItemsSourceProperty)
            {
                CardScroller.Offset = default;
            }
        };

        // Scrolling, resizing and added cards all end in a layout. Looked at afterwards, as looking can add cards.
        LayoutUpdated += (_, _) =>
        {
            if (!isLookPending)
            {
                isLookPending = true;
                Dispatcher.UIThread.Post(Look);
            }
        };
    }

    private void Look()
    {
        isLookPending = false;
        if (!IsEffectivelyVisible || DataContext is not ICardPage page || CardList.ItemsPanelRoot is not CardGrid grid || !IsLaidOut(grid))
        {
            return;
        }

        page.Rows.Fit(grid.ColumnCount);

        // Cards just added or removed have no place yet, and the layout that gives them one looks again.
        if (IsLaidOut(grid) && grid.Children.Count > 0 && grid.SecondToLastRowTop < CardScroller.Offset.Y + CardScroller.Viewport.Height)
        {
            page.Rows.ReachEnd();
        }
    }

    private bool IsLaidOut(CardGrid grid)
        => grid.IsMeasureValid && grid.IsArrangeValid && grid.ColumnCount > 0 && CardScroller.Viewport.Height > 0;
}
