namespace Markwardt.SteamCurator;

/// <summary>The state behind the main window: signing in and out, around the lists of games.</summary>
internal interface IMainViewModel : INotifyPropertyChanged
{
    /// <summary>Gets or sets the account name.</summary>
    string Username { get; set; }

    /// <summary>Gets or sets the password.</summary>
    string Password { get; set; }

    /// <summary>Gets whether a sign in is in progress.</summary>
    bool IsBusy { get; }

    /// <summary>Gets whether an account is signed in.</summary>
    bool IsSignedIn { get; }

    /// <summary>Gets the current stage of the sign in.</summary>
    string? Status { get; }

    /// <summary>Gets whether <see cref="Status"/> is telling how signing in is going.</summary>
    bool IsSigningIn { get; }

    /// <summary>Gets why the last sign in or sign out failed.</summary>
    string? ErrorMessage { get; }

    /// <summary>Gets a problem to show alongside the games.</summary>
    string? Warning { get; }

    /// <summary>Gets the account that can be signed in without a password, or null if none is saved.</summary>
    string? SavedAccountName { get; }

    /// <summary>Gets the signed in account's lists of games.</summary>
    ILibraryViewModel Library { get; }

    /// <summary>Gets the Steam Guard prompt.</summary>
    ISteamGuardPrompt Guard { get; }

    /// <summary>Gets the command that signs in.</summary>
    IAsyncRelayCommand SignInCommand { get; }

    /// <summary>Gets the command that shows the saved session's account, doing nothing if there is none.</summary>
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

    /// <summary>Initializes a new instance of the <see cref="MainViewModel"/> class.</summary>
    /// <param name="library">Signs in to Steam.</param>
    /// <param name="guard">Answers Steam Guard challenges.</param>
    /// <param name="store">Keeps the session between runs.</param>
    /// <param name="lists">Shows the signed in account's lists of games.</param>
    public MainViewModel(ISteamLibrary library, ISteamGuardPrompt guard, ISessionStore store, ILibraryViewModel lists)
    {
        this.library = library;
        this.store = store;
        Guard = guard;
        Library = lists;
        Library.SessionRejected += OnSessionRejected;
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
    [NotifyPropertyChangedFor(nameof(IsSigningIn))]
    public partial bool IsBusy { get; private set; }

    /// <inheritdoc />
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsSigningIn))]
    public partial bool IsSignedIn { get; private set; }

    /// <inheritdoc />
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsSigningIn))]
    public partial string? Status { get; private set; }

    /// <inheritdoc />
    public bool IsSigningIn => IsBusy && !IsSignedIn && Status is not null;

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
    public ILibraryViewModel Library { get; }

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
                SteamSession session = await library.SignIn(Username.Trim(), Password, Guard, progress, cancellation);
                Password = string.Empty;
                IsSignedIn = true;
                await Remember(session);
                Show(session);
            },
            cancellation);

    // The lists are shown at once: signing in to Steam happens behind them, as part of loading them.
    private Task Resume(CancellationToken cancellation = default)
        => Attempt(
            async _ =>
            {
                SteamSession? session = await store.Load(cancellation);
                SavedAccountName = session?.AccountName;
                if (session is null)
                {
                    return;
                }

                Username = session.AccountName;
                IsSignedIn = true;
                Show(session);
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
        // The sign in succeeded, so failing to save only costs signing in again next time.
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

    // Not awaited: the lists load behind their own screen, which reports its own progress and failures.
    private void Show(SteamSession session)
        => _ = Library.Open(session);

    private async void OnSessionRejected(string message)
    {
        await SignOut();
        ErrorMessage ??= message;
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

        Library.Close();
        Password = string.Empty;
        Warning = null;
        IsSignedIn = false;
    }
}
