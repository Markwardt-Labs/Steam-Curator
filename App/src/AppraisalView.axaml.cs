namespace Markwardt.SteamCurator;

/// <summary>The box where the user appraises a game and lists what they liked and disliked about it. Escape closes it.</summary>
internal sealed partial class AppraisalView : UserControl
{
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
    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (!e.Handled && e.Key == Key.Escape && DataContext is IAppraisalEditor editor)
        {
            editor.CloseCommand.Execute(null);
            e.Handled = true;
        }
    }

    // Somewhere in the box in any case, so that Escape is heard.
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
            CloseAppraisalButton.Focus(NavigationMethod.Tab);
        }
    }
}
