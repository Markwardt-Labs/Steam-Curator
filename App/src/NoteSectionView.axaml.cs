namespace Markwardt.SteamCurator;

/// <summary>
/// One list of what was liked or disliked. Enter goes on to a new aspect, and Backspace in an empty one deletes it.
/// </summary>
internal sealed partial class NoteSectionView : UserControl
{
    /// <summary>Initializes a new instance of the <see cref="NoteSectionView"/> class.</summary>
    public NoteSectionView()
    {
        InitializeComponent();

        // Ahead of the text box, which takes Backspace for itself.
        AddHandler(KeyDownEvent, OnTyping, RoutingStrategies.Tunnel);
    }

    /// <summary>Takes the keyboard to the last aspect.</summary>
    public void TakeFocus()
    {
        if (DataContext is INoteSection section)
        {
            WriteIn(section.Aspects[^1]);
        }
    }

    private void OnTyping(object? sender, KeyEventArgs args)
    {
        if (DataContext is not INoteSection section || args.Source is not TextBox { DataContext: INoteAspect aspect } box)
        {
            return;
        }

        if (args.Key == Key.Enter)
        {
            WriteIn(section.Add(aspect));
            args.Handled = true;
        }
        else if (args.Key == Key.Back && string.IsNullOrEmpty(box.Text) && section.Aspects.Count > 1)
        {
            WriteIn(section.Remove(aspect));
            args.Handled = true;
        }
    }

    private void Add(object? sender, RoutedEventArgs args)
    {
        if (DataContext is INoteSection section)
        {
            WriteIn(section.Add());
        }
    }

    private void Delete(object? sender, RoutedEventArgs args)
    {
        if (DataContext is INoteSection section && sender is Button { DataContext: INoteAspect aspect })
        {
            WriteIn(section.Remove(aspect));
        }
    }

    // Laid out at once, so that keys pressed next already go to the new box.
    private void WriteIn(INoteAspect aspect)
    {
        UpdateLayout();
        TextBox box = this.GetVisualDescendants().OfType<TextBox>().First(x => x.DataContext == aspect);
        // Not as by Tab, which would select what is there for the next key to replace.
        box.Focus();
        box.CaretIndex = box.Text?.Length ?? 0;
        box.ClearSelection();
    }
}
