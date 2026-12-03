namespace Markwardt.SteamCurator;

/// <summary>Answers Steam Guard challenges by asking the user through bindable state.</summary>
internal interface ISteamGuardPrompt : IAuthenticator, INotifyPropertyChanged
{
    /// <summary>Gets the text explaining the current challenge, or null when there is none.</summary>
    string? Message { get; }

    /// <summary>Gets whether the user is being asked for a code.</summary>
    bool IsCodeRequested { get; }

    /// <summary>Gets whether the user is being asked how to confirm the sign in.</summary>
    bool IsConfirmationRequested { get; }

    /// <summary>Gets or sets the code the user is typing.</summary>
    string Code { get; set; }

    /// <summary>Gets the command that sends the typed code.</summary>
    IRelayCommand SubmitCodeCommand { get; }

    /// <summary>Gets the command that chooses to approve the sign in with the mobile app.</summary>
    IRelayCommand ApproveInAppCommand { get; }

    /// <summary>Gets the command that chooses to type a code instead.</summary>
    IRelayCommand EnterCodeCommand { get; }

    /// <summary>Cancels any pending challenge and clears the prompt.</summary>
    void Reset();
}

/// <inheritdoc cref="ISteamGuardPrompt" />
internal sealed partial class SteamGuardPrompt : ObservableObject, ISteamGuardPrompt
{
    private readonly IUiDispatcher dispatcher;
    private TaskCompletionSource<string>? code;
    private TaskCompletionSource<bool>? confirmation;

    /// <summary>Initializes a new instance of the <see cref="SteamGuardPrompt"/> class.</summary>
    /// <param name="dispatcher">Moves Steam's challenges onto the UI thread.</param>
    public SteamGuardPrompt(IUiDispatcher dispatcher)
    {
        this.dispatcher = dispatcher;
        SubmitCodeCommand = new RelayCommand(SubmitCode, () => IsCodeRequested && !string.IsNullOrWhiteSpace(Code));
        ApproveInAppCommand = new RelayCommand(() => Confirm(true));
        EnterCodeCommand = new RelayCommand(() => Confirm(false));
    }

    /// <inheritdoc />
    [ObservableProperty]
    public partial string? Message { get; private set; }

    /// <inheritdoc />
    [ObservableProperty]
    public partial bool IsCodeRequested { get; private set; }

    /// <inheritdoc />
    [ObservableProperty]
    public partial bool IsConfirmationRequested { get; private set; }

    /// <inheritdoc />
    [ObservableProperty]
    public partial string Code { get; set; } = string.Empty;

    /// <inheritdoc />
    public IRelayCommand SubmitCodeCommand { get; }

    /// <inheritdoc />
    public IRelayCommand ApproveInAppCommand { get; }

    /// <inheritdoc />
    public IRelayCommand EnterCodeCommand { get; }

    /// <inheritdoc />
    public Task<string> GetDeviceCodeAsync(bool previousCodeWasIncorrect)
        => RequestCode("Enter the code from your Steam Mobile App.", previousCodeWasIncorrect);

    /// <inheritdoc />
    public Task<string> GetEmailCodeAsync(string email, bool previousCodeWasIncorrect)
        => RequestCode($"Enter the code Steam emailed to {email}.", previousCodeWasIncorrect);

    /// <inheritdoc />
    public Task<bool> AcceptDeviceConfirmationAsync()
        => dispatcher.Invoke(() =>
        {
            confirmation = new(TaskCreationOptions.RunContinuationsAsynchronously);
            Message = "Confirm this sign in with the Steam Mobile App, or enter a code instead.";
            IsConfirmationRequested = true;
            return confirmation.Task;
        });

    /// <inheritdoc />
    public void Reset()
    {
        code?.TrySetCanceled();
        confirmation?.TrySetCanceled();
        code = null;
        confirmation = null;
        Code = string.Empty;
        Message = null;
        IsCodeRequested = false;
        IsConfirmationRequested = false;
    }

    partial void OnCodeChanged(string value)
        => SubmitCodeCommand.NotifyCanExecuteChanged();

    partial void OnIsCodeRequestedChanged(bool value)
        => SubmitCodeCommand.NotifyCanExecuteChanged();

    private Task<string> RequestCode(string request, bool previousCodeWasIncorrect)
        => dispatcher.Invoke(() =>
        {
            code = new(TaskCreationOptions.RunContinuationsAsynchronously);
            Code = string.Empty;
            Message = previousCodeWasIncorrect ? $"That code was not accepted. {request}" : request;
            IsCodeRequested = true;
            return code.Task;
        });

    private void SubmitCode()
    {
        IsCodeRequested = false;
        Message = "Checking the code...";
        code?.TrySetResult(Code.Trim());
    }

    private void Confirm(bool useApp)
    {
        IsConfirmationRequested = false;
        Message = useApp ? "Waiting for approval in the Steam Mobile App..." : null;
        confirmation?.TrySetResult(useApp);
    }
}
