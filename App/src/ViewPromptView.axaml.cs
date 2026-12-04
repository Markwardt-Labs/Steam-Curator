namespace Markwardt.SteamCurator;

/// <summary>The box over the games that asks about a view or a custom tag. Enter goes ahead from the name, and Escape cancels.</summary>
internal sealed partial class ViewPromptView : UserControl
{
    /// <summary>Initializes a new instance of the <see cref="ViewPromptView"/> class.</summary>
    public ViewPromptView()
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
        if (e.Handled || DataContext is not IViewPrompt prompt)
        {
            return;
        }

        if (e.Key == Key.Escape)
        {
            prompt.CancelCommand.Execute(null);
            e.Handled = true;
        }
        else if (e.Key == Key.Enter && prompt.ConfirmCommand.CanExecute(null))
        {
            prompt.ConfirmCommand.Execute(null);
            e.Handled = true;
        }
    }

    // A confirmation starts on Cancel, so that a stray Enter changes nothing.
    private void TakeFocus()
    {
        if (DataContext is not IViewPrompt prompt)
        {
            return;
        }

        if (prompt.IsNameAsked)
        {
            PromptNameBox.Focus(NavigationMethod.Tab);
            PromptNameBox.SelectAll();
        }
        else
        {
            PromptCancelButton.Focus(NavigationMethod.Tab);
        }
    }
}
