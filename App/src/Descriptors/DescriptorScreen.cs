namespace Markwardt.SteamCurator;

/// <summary>The screen where the describing of games is set up and the descriptor tree is looked after.</summary>
internal interface IDescriptorScreen : INotifyPropertyChanged
{
    /// <summary>Gets the AI tools that can be chosen.</summary>
    IReadOnlyList<PromptProvider> Providers { get; }

    /// <summary>Gets or sets the AI tool that is used.</summary>
    PromptProvider Provider { get; set; }

    /// <summary>Gets or sets whether games may be described.</summary>
    bool IsAllowed { get; set; }

    /// <summary>Gets how far describing has got.</summary>
    string Progress { get; }

    /// <summary>Gets whether describing is under way.</summary>
    bool IsDescribing { get; }

    /// <summary>Gets what last went wrong, or null.</summary>
    string? Problem { get; }

    /// <summary>Gets or sets what the user asks of the tree in their own words.</summary>
    string Request { get; set; }

    /// <summary>Gets what asking for changes to the tree is called.</summary>
    string ProposeText { get; }

    /// <summary>Gets whether changes are being asked for.</summary>
    bool IsProposing { get; }

    /// <summary>Gets the changes waiting to be accepted, in words.</summary>
    IReadOnlyList<string> Changes { get; }

    /// <summary>Gets whether changes are waiting to be accepted.</summary>
    bool HasChanges { get; }

    /// <summary>Gets what accepting the changes leads to.</summary>
    string Consequence { get; }

    /// <summary>Gets whether there is a change to undo.</summary>
    bool CanUndo { get; }

    /// <summary>Gets how many games are behind the tree, or null when none are.</summary>
    string? Outdated { get; }

    /// <summary>Gets the tree, branch by branch.</summary>
    IReadOnlyList<DescriptorBranch> Branches { get; }

    /// <summary>Gets the command that leaves the screen.</summary>
    IRelayCommand BackCommand { get; }

    /// <summary>Gets the command that asks for changes to the tree.</summary>
    IAsyncRelayCommand ProposeCommand { get; }

    /// <summary>Gets the command that makes the changes shown.</summary>
    IAsyncRelayCommand AcceptCommand { get; }

    /// <summary>Gets the command that drops the changes shown, or stops asking for them.</summary>
    IRelayCommand CancelCommand { get; }

    /// <summary>Gets the command that takes back the last change to the tree.</summary>
    IAsyncRelayCommand UndoCommand { get; }

    /// <summary>Gets the command that has the games behind the tree described again.</summary>
    IAsyncRelayCommand RedescribeCommand { get; }

    /// <summary>Stops following the descriptors and abandons what is being asked for.</summary>
    void Close();
}

/// <inheritdoc cref="IDescriptorScreen" />
internal sealed partial class DescriptorScreen : ObservableObject, IDescriptorScreen
{
    private readonly IDescriptorService descriptors;
    private IReadOnlyList<TreeChange> proposed = [];
    private int listedVersion = -1;
    private int listedCount = -1;

    /// <summary>Initializes a new instance of the <see cref="DescriptorScreen"/> class.</summary>
    /// <param name="descriptors">Keeps the tree and describes games.</param>
    /// <param name="close">Leaves the screen.</param>
    public DescriptorScreen(IDescriptorService descriptors, Action close)
    {
        this.descriptors = descriptors;
        BackCommand = new RelayCommand(close);
        ProposeCommand = new AsyncRelayCommand(Propose, () => descriptors.IsOpen && !HasChanges);
        AcceptCommand = new AsyncRelayCommand(Accept);
        CancelCommand = new RelayCommand(Cancel);
        UndoCommand = new AsyncRelayCommand(() => Keep(() => descriptors.Undo()), () => CanUndo);
        RedescribeCommand = new AsyncRelayCommand(() => Keep(() => descriptors.Redescribe()));
        descriptors.Changed += Follow;
        descriptors.Described += OnDescribed;
        Follow();
    }

    /// <inheritdoc />
    public IReadOnlyList<PromptProvider> Providers { get; } = [PromptProvider.Claude, PromptProvider.Codex];

    /// <inheritdoc />
    public PromptProvider Provider
    {
        get => descriptors.Settings.Provider;
        set => _ = Keep(() => descriptors.Configure(descriptors.Settings with { Provider = value }));
    }

    /// <inheritdoc />
    public bool IsAllowed
    {
        get => descriptors.Settings.IsAllowed;
        set => _ = Keep(() => descriptors.Configure(descriptors.Settings with { IsAllowed = value }));
    }

    /// <inheritdoc />
    [ObservableProperty]
    public partial string Progress { get; private set; } = string.Empty;

    /// <inheritdoc />
    [ObservableProperty]
    public partial bool IsDescribing { get; private set; }

    /// <inheritdoc />
    [ObservableProperty]
    public partial string? Problem { get; private set; }

    /// <inheritdoc />
    [ObservableProperty]
    public partial string Request { get; set; } = string.Empty;

    /// <inheritdoc />
    [ObservableProperty]
    public partial string ProposeText { get; private set; } = string.Empty;

    /// <inheritdoc />
    [ObservableProperty]
    public partial bool IsProposing { get; private set; }

    /// <inheritdoc />
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasChanges))]
    public partial IReadOnlyList<string> Changes { get; private set; } = [];

    /// <inheritdoc />
    public bool HasChanges => Changes.Count > 0;

    /// <inheritdoc />
    [ObservableProperty]
    public partial string Consequence { get; private set; } = string.Empty;

    /// <inheritdoc />
    [ObservableProperty]
    public partial bool CanUndo { get; private set; }

    /// <inheritdoc />
    [ObservableProperty]
    public partial string? Outdated { get; private set; }

    /// <inheritdoc />
    [ObservableProperty]
    public partial IReadOnlyList<DescriptorBranch> Branches { get; private set; } = [];

    /// <inheritdoc />
    public IRelayCommand BackCommand { get; }

    /// <inheritdoc />
    public IAsyncRelayCommand ProposeCommand { get; }

    /// <inheritdoc />
    public IAsyncRelayCommand AcceptCommand { get; }

    /// <inheritdoc />
    public IRelayCommand CancelCommand { get; }

    /// <inheritdoc />
    public IAsyncRelayCommand UndoCommand { get; }

    /// <inheritdoc />
    public IAsyncRelayCommand RedescribeCommand { get; }

    /// <inheritdoc />
    public void Close()
    {
        descriptors.Changed -= Follow;
        descriptors.Described -= OnDescribed;
        ProposeCommand.Cancel();
    }

    private async Task Propose(CancellationToken cancellation = default)
    {
        IsProposing = true;
        Problem = null;
        try
        {
            IReadOnlyList<TreeChange> changes = await descriptors.Propose(Request, cancellation);
            cancellation.ThrowIfCancellationRequested();
            Offer(changes);
            if (changes.Count == 0)
            {
                Problem = "No changes were suggested.";
            }
        }
        catch (OperationCanceledException) when (cancellation.IsCancellationRequested)
        {
        }
        catch (Exception exception) when (exception is AiRefusedException or AiUnavailableException or SteamStoreException or IOException or UnauthorizedAccessException or InvalidDataException)
        {
            Problem = exception.Message;
        }
        finally
        {
            IsProposing = false;
        }
    }

    private async Task Accept(CancellationToken cancellation = default)
    {
        IReadOnlyList<TreeChange> accepted = proposed;
        Offer([]);
        Request = string.Empty;
        await Keep(() => descriptors.Accept(accepted, cancellation));
    }

    private void Cancel()
    {
        ProposeCommand.Cancel();
        Offer([]);
    }

    private void Offer(IReadOnlyList<TreeChange> changes)
    {
        proposed = changes;
        int affected = descriptors.Affected(changes);
        Consequence = changes.Count == 0 ? string.Empty
            : affected == 0 ? "No described game needs to be described again."
            : string.Create(CultureInfo.InvariantCulture, $"{affected:N0} described games would be behind the tree until they are redescribed.");
        Changes = changes.Select(Say).ToList();
        ProposeCommand.NotifyCanExecuteChanged();
    }

    private string Say(TreeChange change)
    {
        string old = descriptors.Tree.Find(change.Id)?.Name ?? string.Empty;
        return change.Kind switch
        {
            TreeChangeKind.Add => $"Add \"{change.Name}\" under {change.Category}: {change.Definition}",
            TreeChangeKind.Redefine => $"Redefine \"{old}\": {change.Definition}",
            TreeChangeKind.Rename => $"Rename \"{old}\" to \"{change.Name}\"",
            TreeChangeKind.Move => $"Move \"{old}\" under {change.Category}",
            TreeChangeKind.Remove => $"Remove \"{old}\"",
            _ => $"Merge \"{old}\" into \"{descriptors.Tree.Find(change.IntoId)?.Name}\""
        };
    }

    private async Task Keep(Func<Task> change)
    {
        try
        {
            await change();
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or InvalidDataException)
        {
            Problem = $"That could not be saved. {exception.Message}";
        }
    }

    private void OnDescribed(IReadOnlyList<uint> appIds)
    {
        listedVersion = -1;
        Follow();
    }

    private void Follow()
    {
        OnPropertyChanged(nameof(Provider));
        OnPropertyChanged(nameof(IsAllowed));
        IsDescribing = descriptors.IsRunning;
        Progress = descriptors.IsRunning
            ? string.Create(CultureInfo.InvariantCulture, $"Describing {descriptors.RunningCount:N0} games, {descriptors.WaitingCount:N0} more waiting.")
            : descriptors.WaitingCount == 0 ? "No games are waiting to be described."
            : string.Create(CultureInfo.InvariantCulture, $"{descriptors.WaitingCount:N0} waiting to be described.");
        if (!IsProposing && !HasChanges)
        {
            Problem = descriptors.Problem ?? Problem;
        }

        ProposeText = descriptors.Tree.Descriptors.Count == 0 ? "Create Tree" : "Update Tree";
        CanUndo = descriptors.CanUndo;
        int outdated = descriptors.OutdatedCount;
        Outdated = outdated == 0 ? null : string.Create(CultureInfo.InvariantCulture, $"Outdated: {outdated:N0} described games have not been checked against the current tree.");
        ProposeCommand.NotifyCanExecuteChanged();
        UndoCommand.NotifyCanExecuteChanged();

        // Listing the tree anew would send the user back to the top of it, and counting games for each descriptor takes a moment.
        if (listedVersion != descriptors.Tree.Version || listedCount != descriptors.Descriptions.Count)
        {
            listedVersion = descriptors.Tree.Version;
            listedCount = descriptors.Descriptions.Count;
            Branches = descriptors.Tree.Descriptors
                .GroupBy(x => x.Category)
                .OrderBy(x => x.Key, StringComparer.CurrentCultureIgnoreCase)
                .Select(x => new DescriptorBranch
                {
                    Category = x.Key.Replace("/", " / ", StringComparison.Ordinal),
                    Descriptors = x.OrderBy(d => d.Name, StringComparer.CurrentCultureIgnoreCase).Select(Line).ToList()
                })
                .ToList();
        }
    }

    private DescriptorLine Line(Descriptor descriptor)
    {
        string count = string.Create(CultureInfo.InvariantCulture, $"{descriptors.Count(descriptor.Id):N0}");
        return new()
        {
            Name = descriptor.Name,
            Definition = descriptor.Definition,
            Detail = descriptor.Kind == DescriptorKind.Judgment ? $"judgment, {count}" : count
        };
    }
}
