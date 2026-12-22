namespace Markwardt.SteamCurator;

/// <summary>
/// One list of what was liked or disliked. Enter goes on to a new aspect, the Up and Down keys to the one above or below, and
/// Backspace pressed in an empty one deletes it.
/// </summary>
internal sealed partial class NoteSectionView : UserControl
{
    private TopLevel? window;
    private bool isBackHeld;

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

    /// <inheritdoc />
    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);

        // Heard at the window, since the key may be released after the keyboard has gone elsewhere.
        window = TopLevel.GetTopLevel(this);
        window?.AddHandler(KeyUpEvent, OnReleased, handledEventsToo: true);
        if (window is WindowBase shown)
        {
            shown.Deactivated += OnDeactivated;
        }
    }

    /// <inheritdoc />
    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnDetachedFromVisualTree(e);
        window?.RemoveHandler(KeyUpEvent, OnReleased);
        if (window is WindowBase shown)
        {
            shown.Deactivated -= OnDeactivated;
        }

        isBackHeld = false;
    }

    private void OnReleased(object? sender, KeyEventArgs args)
    {
        if (args.Key == Key.Back)
        {
            isBackHeld = false;
        }
    }

    // A key let go while another window is in front is never heard of.
    private void OnDeactivated(object? sender, EventArgs args)
        => isBackHeld = false;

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
        else if (args.Key == Key.Back)
        {
            // A held key repeats its press with no release between.
            bool isRepeat = isBackHeld;
            isBackHeld = true;
            if (string.IsNullOrEmpty(box.Text) && section.Aspects.Count > 1)
            {
                // Holding the key only empties an aspect: deleting it takes a press of its own.
                if (!isRepeat)
                {
                    WriteIn(section.Remove(aspect));
                }

                args.Handled = true;
            }
        }
        else if (args.Key is Key.Up or Key.Down && args.KeyModifiers == KeyModifiers.None)
        {
            int index = section.Aspects.IndexOf(aspect) + (args.Key == Key.Up ? -1 : 1);
            if (index >= 0 && index < section.Aspects.Count)
            {
                WriteIn(section.Aspects[index]);
            }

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
        box.BringIntoView();
        // Selection and all, or what was selected there before would draw the cursor back to its start.
        int end = box.Text?.Length ?? 0;
        box.SelectionStart = end;
        box.SelectionEnd = end;
        box.CaretIndex = end;
    }
}
