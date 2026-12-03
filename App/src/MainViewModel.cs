namespace Markwardt.SteamCurator;

/// <summary>The state behind the main window: the sign in form and the list of owned games.</summary>
internal interface IMainViewModel : INotifyPropertyChanged
{
    /// <summary>Gets or sets the account name.</summary>
    string Username { get; set; }

    /// <summary>Gets or sets the password.</summary>
    string Password { get; set; }

    /// <summary>Gets or sets the text that game names must contain to be listed.</summary>
    string Filter { get; set; }

    /// <summary>Gets whether a sign in is in progress.</summary>
    bool IsBusy { get; }

    /// <summary>Gets whether the owned games have been loaded.</summary>
    bool IsSignedIn { get; }

    /// <summary>Gets the current stage of the sign in.</summary>
    string? Status { get; }

    /// <summary>Gets why the last sign in failed.</summary>
    string? ErrorMessage { get; }

    /// <summary>Gets the games that match the filter.</summary>
    IReadOnlyList<OwnedGame> Games { get; }

    /// <summary>Gets a count of the listed games.</summary>
    string Summary { get; }

    /// <summary>Gets the Steam Guard prompt.</summary>
    ISteamGuardPrompt Guard { get; }

    /// <summary>Gets the command that signs in and loads the games.</summary>
    IAsyncRelayCommand SignInCommand { get; }

    /// <summary>Gets the command that abandons a sign in.</summary>
    IRelayCommand CancelCommand { get; }

    /// <summary>Gets the command that discards the games and returns to the sign in form.</summary>
    IRelayCommand SignOutCommand { get; }
}

/// <inheritdoc cref="IMainViewModel" />
internal sealed partial class MainViewModel : ObservableObject, IMainViewModel
{
    private readonly ISteamLibrary library;
    private IReadOnlyList<OwnedGame> owned = [];

    /// <summary>Initializes a new instance of the <see cref="MainViewModel"/> class.</summary>
    /// <param name="library">Reads the owned games.</param>
    /// <param name="guard">Answers Steam Guard challenges.</param>
    public MainViewModel(ISteamLibrary library, ISteamGuardPrompt guard)
    {
        this.library = library;
        Guard = guard;
        SignInCommand = new AsyncRelayCommand(SignIn, () => !string.IsNullOrWhiteSpace(Username) && !string.IsNullOrEmpty(Password));
        CancelCommand = new RelayCommand(SignInCommand.Cancel);
        SignOutCommand = new RelayCommand(SignOut);
    }

    /// <inheritdoc />
    [ObservableProperty]
    public partial string Username { get; set; } = string.Empty;

    /// <inheritdoc />
    [ObservableProperty]
    public partial string Password { get; set; } = string.Empty;

    /// <inheritdoc />
    [ObservableProperty]
    public partial string Filter { get; set; } = string.Empty;

    /// <inheritdoc />
    [ObservableProperty]
    public partial bool IsBusy { get; private set; }

    /// <inheritdoc />
    [ObservableProperty]
    public partial bool IsSignedIn { get; private set; }

    /// <inheritdoc />
    [ObservableProperty]
    public partial string? Status { get; private set; }

    /// <inheritdoc />
    [ObservableProperty]
    public partial string? ErrorMessage { get; private set; }

    /// <inheritdoc />
    [ObservableProperty]
    public partial IReadOnlyList<OwnedGame> Games { get; private set; } = [];

    /// <inheritdoc />
    [ObservableProperty]
    public partial string Summary { get; private set; } = string.Empty;

    /// <inheritdoc />
    public ISteamGuardPrompt Guard { get; }

    /// <inheritdoc />
    public IAsyncRelayCommand SignInCommand { get; }

    /// <inheritdoc />
    public IRelayCommand CancelCommand { get; }

    /// <inheritdoc />
    public IRelayCommand SignOutCommand { get; }

    partial void OnUsernameChanged(string value)
        => SignInCommand.NotifyCanExecuteChanged();

    partial void OnPasswordChanged(string value)
        => SignInCommand.NotifyCanExecuteChanged();

    partial void OnFilterChanged(string value)
        => ApplyFilter();

    private async Task SignIn(CancellationToken cancellation = default)
    {
        IsBusy = true;
        ErrorMessage = null;
        try
        {
            Progress<string> progress = new(stage =>
            {
                // Reports are posted, so one can arrive after the sign in has already ended.
                if (IsBusy)
                {
                    Status = stage;
                }
            });
            owned = await library.GetOwnedGames(Username.Trim(), Password, Guard, progress, cancellation);
            Password = string.Empty;
            Filter = string.Empty;
            ApplyFilter();
            IsSignedIn = true;
        }
        catch (OperationCanceledException) when (cancellation.IsCancellationRequested)
        {
        }
        catch (SteamLibraryException exception)
        {
            ErrorMessage = exception.Message;
        }
        catch (Exception exception)
        {
            // The last line of defense: anything else would otherwise end the process.
            ErrorMessage = $"Unexpected error: {exception.Message}";
        }
        finally
        {
            IsBusy = false;
            Status = null;
            Guard.Reset();
        }
    }

    private void SignOut()
    {
        owned = [];
        Filter = string.Empty;
        ApplyFilter();
        IsSignedIn = false;
    }

    private void ApplyFilter()
    {
        string filter = Filter.Trim();
        Games = owned.Where(game => game.Name.Contains(filter, StringComparison.CurrentCultureIgnoreCase)).ToList();
        string noun = owned.Count == 1 ? "game" : "games";
        Summary = Games.Count == owned.Count ? $"{owned.Count} {noun}" : $"{Games.Count} of {owned.Count} {noun}";
    }
}
