namespace Markwardt.SteamCurator;

/// <summary>
/// A question about a view or a custom tag, asked over the games before anything is changed: for a name, or to confirm.
/// </summary>
internal interface IViewPrompt : INotifyPropertyChanged
{
    /// <summary>Gets the heading.</summary>
    string Title { get; }

    /// <summary>Gets what is asked, empty where the heading and the name field say enough.</summary>
    string Message { get; }

    /// <summary>Gets whether a name is asked for rather than only a confirmation.</summary>
    bool IsNameAsked { get; }

    /// <summary>Gets or sets the name typed.</summary>
    string Name { get; set; }

    /// <summary>Gets the label of the button that goes ahead.</summary>
    string ConfirmText { get; }

    /// <summary>Gets why going ahead failed, or null.</summary>
    string? ErrorMessage { get; }

    /// <summary>Gets the command that goes ahead.</summary>
    IAsyncRelayCommand ConfirmCommand { get; }

    /// <summary>Gets the command that leaves everything as it was.</summary>
    IRelayCommand CancelCommand { get; }
}

/// <inheritdoc cref="IViewPrompt" />
internal sealed partial class ViewPrompt : ObservableObject, IViewPrompt
{
    private readonly Func<string, Task<string?>> confirm;

    /// <summary>Initializes a new instance of the <see cref="ViewPrompt"/> class.</summary>
    /// <param name="title">The heading.</param>
    /// <param name="message">What is asked.</param>
    /// <param name="confirmText">The label of the button that goes ahead.</param>
    /// <param name="name">The name to start with, or null if only a confirmation is asked for.</param>
    /// <param name="confirm">Goes ahead with the trimmed name, answering why it could not, or null if it did.</param>
    /// <param name="cancel">Closes the prompt.</param>
    public ViewPrompt(string title, string message, string confirmText, string? name, Func<string, Task<string?>> confirm, Action cancel)
    {
        this.confirm = confirm;
        Title = title;
        Message = message;
        ConfirmText = confirmText;
        IsNameAsked = name is not null;
        Name = name ?? string.Empty;
        ConfirmCommand = new AsyncRelayCommand(Confirm);
        CancelCommand = new RelayCommand(cancel);
    }

    /// <inheritdoc />
    public string Title { get; }

    /// <inheritdoc />
    public string Message { get; }

    /// <inheritdoc />
    public bool IsNameAsked { get; }

    /// <inheritdoc />
    [ObservableProperty]
    public partial string Name { get; set; }

    /// <inheritdoc />
    public string ConfirmText { get; }

    /// <inheritdoc />
    [ObservableProperty]
    public partial string? ErrorMessage { get; private set; }

    /// <inheritdoc />
    public IAsyncRelayCommand ConfirmCommand { get; }

    /// <inheritdoc />
    public IRelayCommand CancelCommand { get; }

    private async Task Confirm()
    {
        ErrorMessage = null;
        ErrorMessage = await confirm(Name.Trim());
    }
}
