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

    /// <summary>Gets why the last sign in or sign out failed.</summary>
    string? ErrorMessage { get; }

    /// <summary>Gets a problem to show alongside the games.</summary>
    string? Warning { get; }

    /// <summary>Gets the account that can be signed in without a password, or null if none is saved.</summary>
    string? SavedAccountName { get; }

    /// <summary>Gets the games that match the filter.</summary>
    IReadOnlyList<OwnedGame> Games { get; }

    /// <summary>Gets a count of the listed games.</summary>
    string Summary { get; }

    /// <summary>Gets the Steam Guard prompt.</summary>
    ISteamGuardPrompt Guard { get; }

    /// <summary>Gets the command that signs in and loads the games.</summary>
    IAsyncRelayCommand SignInCommand { get; }

    /// <summary>Gets the command that signs in with the saved session, doing nothing if there is none.</summary>
    IAsyncRelayCommand ResumeCommand { get; }

    /// <summary>Gets the command that abandons a sign in.</summary>
    IRelayCommand CancelCommand { get; }

    /// <summary>Gets the command that forgets the saved session and returns to an empty sign in form.</summary>
    IAsyncRelayCommand SignOutCommand { get; }
}

/// <inheritdoc cref="IMainViewModel" />
internal sealed partial class MainViewModel : ObservableObject, IMainViewModel
{
    private readonly ISteamLibrary library;
    private readonly ISessionStore store;
    private IReadOnlyList<OwnedGame> owned = [];

    /// <summary>Initializes a new instance of the <see cref="MainViewModel"/> class.</summary>
    /// <param name="library">Reads the owned games.</param>
    /// <param name="guard">Answers Steam Guard challenges.</param>
    /// <param name="store">Keeps the session between runs.</param>
    public MainViewModel(ISteamLibrary library, ISteamGuardPrompt guard, ISessionStore store)
    {
        this.library = library;
        this.store = store;
        Guard = guard;
        SignInCommand = new AsyncRelayCommand(SignIn, () => !IsBusy && !string.IsNullOrWhiteSpace(Username) && !string.IsNullOrEmpty(Password));
        ResumeCommand = new AsyncRelayCommand(Resume, () => !IsBusy);
        CancelCommand = new RelayCommand(Cancel);
        SignOutCommand = new AsyncRelayCommand(SignOut, () => !IsBusy);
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
    public partial string? Warning { get; private set; }

    /// <inheritdoc />
    [ObservableProperty]
    public partial string? SavedAccountName { get; private set; }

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
    public IAsyncRelayCommand ResumeCommand { get; }

    /// <inheritdoc />
    public IRelayCommand CancelCommand { get; }

    /// <inheritdoc />
    public IAsyncRelayCommand SignOutCommand { get; }

    partial void OnUsernameChanged(string value)
        => SignInCommand.NotifyCanExecuteChanged();

    partial void OnPasswordChanged(string value)
        => SignInCommand.NotifyCanExecuteChanged();

    partial void OnFilterChanged(string value)
        => ApplyFilter();

    partial void OnIsBusyChanged(bool value)
    {
        SignInCommand.NotifyCanExecuteChanged();
        ResumeCommand.NotifyCanExecuteChanged();
        SignOutCommand.NotifyCanExecuteChanged();
    }

    private Task SignIn(CancellationToken cancellation = default)
        => Attempt(
            async progress =>
            {
                SteamSignIn result = await library.SignIn(Username.Trim(), Password, Guard, progress, cancellation);
                Password = string.Empty;
                Show(result.Games);
                await Remember(result.Session);
            },
            cancellation);

    private Task Resume(CancellationToken cancellation = default)
        => Attempt(
            async progress =>
            {
                SteamSession? session = await store.Load(cancellation);
                SavedAccountName = session?.AccountName;
                if (session is null)
                {
                    return;
                }

                Username = session.AccountName;
                try
                {
                    Show(await library.Resume(session, progress, cancellation));
                }
                catch (SteamLibraryException exception) when (exception.IsSessionRejected)
                {
                    await store.Delete(cancellation);
                    SavedAccountName = null;
                    throw;
                }
            },
            cancellation);

    private async Task Attempt(Func<IProgress<string>, Task> action, CancellationToken cancellation = default)
    {
        IsBusy = true;
        ErrorMessage = null;
        Warning = null;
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
            await action(progress);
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

    private async Task Remember(SteamSession session)
    {
        // The games are already loaded, so failing to save only costs signing in again next time.
        try
        {
            await store.Save(session);
            SavedAccountName = session.AccountName;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or CryptographicException)
        {
            Warning = $"Your sign in could not be saved: {exception.Message}";
        }
    }

    private void Show(IReadOnlyList<OwnedGame> games)
    {
        owned = games;
        Filter = string.Empty;
        ApplyFilter();
        IsSignedIn = true;
    }

    private void Cancel()
    {
        SignInCommand.Cancel();
        ResumeCommand.Cancel();
    }

    private async Task SignOut()
    {
        ErrorMessage = null;
        try
        {
            await store.Delete();
            SavedAccountName = null;
            Username = string.Empty;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            // Said plainly, because the next start would otherwise sign in unexpectedly.
            ErrorMessage = $"Your saved sign in could not be removed: {exception.Message}";
        }

        owned = [];
        Filter = string.Empty;
        Password = string.Empty;
        Warning = null;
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
