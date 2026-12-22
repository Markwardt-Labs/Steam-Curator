namespace Markwardt.SteamCurator;

/// <summary>The box where the user appraises a game and lists what they liked and disliked about it. Escape closes it.</summary>
internal sealed partial class AppraisalView : UserControl
{
    // The shape of the store's small banner, and the most of a short window that it may take from the lists.
    private readonly double bannerRatio = 460d / 215;
    private readonly double mostBannerShare = 0.4;
    private TopLevel? window;

    /// <summary>Initializes a new instance of the <see cref="AppraisalView"/> class.</summary>
    public AppraisalView()
        => InitializeComponent();

    /// <inheritdoc />
    protected override void OnDataContextChanged(EventArgs e)
    {
        base.OnDataContextChanged(e);

        // Posted, since the box is not on screen until after this.
        Dispatcher.UIThread.Post(TakeFocus, DispatcherPriority.Loaded);
    }

    /// <inheritdoc />
    protected override void OnSizeChanged(SizeChangedEventArgs e)
    {
        base.OnSizeChanged(e);
        BannerArea.Height = Math.Min(AppraisalBox.Width / bannerRatio, e.NewSize.Height * mostBannerShare);
    }

    /// <inheritdoc />
    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);

        // Heard at the window, since the keyboard can be left outside the box, as when a button is disabled while it works.
        window = TopLevel.GetTopLevel(this);
        window?.AddHandler(KeyDownEvent, OnEscape);
    }

    /// <inheritdoc />
    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnDetachedFromVisualTree(e);
        window?.RemoveHandler(KeyDownEvent, OnEscape);
    }

    private void OnEscape(object? sender, KeyEventArgs e)
    {
        if (!e.Handled && e.Key == Key.Escape && DataContext is IAppraisalEditor editor)
        {
            editor.CloseCommand.Execute(null);
            e.Handled = true;
        }
    }

    // Into the box, so that keys do not reach what it covers.
    private void TakeFocus()
    {
        if (DataContext is not IAppraisalEditor editor)
        {
            return;
        }

        if (editor.CanWrite)
        {
            LikedSection.TakeFocus();
        }
        else
        {
            Focus();
        }
    }
}
