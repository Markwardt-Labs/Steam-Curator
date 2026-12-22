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

    /// <summary>Gets whether there is a tree.</summary>
    bool HasTree { get; }

    /// <summary>Gets or sets what the user asks of the tree in their own words.</summary>
    string Request { get; set; }

    /// <summary>Gets whether a tree can be asked for, there being none and nothing else under way.</summary>
    bool IsCreating { get; }

    /// <summary>Gets whether changes to the tree can be asked for or made by hand.</summary>
    bool IsRevising { get; }

    /// <summary>Gets whether changes are being asked for.</summary>
    bool IsProposing { get; }

    /// <summary>Gets whether changes are waiting to be accepted.</summary>
    bool HasChanges { get; }

    /// <summary>Gets how many descriptors the changes waiting would add.</summary>
    int AddedCount { get; }

    /// <summary>Gets how many descriptors the changes waiting would change.</summary>
    int ChangedCount { get; }

    /// <summary>Gets how many descriptors the changes waiting would take out.</summary>
    int RemovedCount { get; }

    /// <summary>Gets what accepting the changes leads to, or null for nothing to speak of.</summary>
    string? Consequence { get; }

    /// <summary>Gets whether there is a change to undo.</summary>
    bool CanUndo { get; }

    /// <summary>Gets how many games are behind the tree, or null when none are.</summary>
    string? Outdated { get; }

    /// <summary>Gets the tree, branch by branch, marked with the changes waiting to be accepted.</summary>
    IReadOnlyList<DescriptorBranch> Branches { get; }

    /// <summary>Gets the form a descriptor is added or edited in, or null when none is open.</summary>
    IDescriptorForm? Form { get; }

    /// <summary>Raised with a branch to bring into sight.</summary>
    event Action<DescriptorBranch>? Revealed;

    /// <summary>Gets the command that leaves the screen.</summary>
    IRelayCommand BackCommand { get; }

    /// <summary>Gets the command that asks for a tree made from the trends in the user's games and anything asked for.</summary>
    IAsyncRelayCommand CreateCommand { get; }

    /// <summary>Gets the command that asks for the changes those trends now call for.</summary>
    IAsyncRelayCommand TrendsCommand { get; }

    /// <summary>Gets the command that asks for the changes the user described.</summary>
    IAsyncRelayCommand RequestCommand { get; }

    /// <summary>Gets the command that opens the form for a new descriptor.</summary>
    IRelayCommand AddCommand { get; }

    /// <summary>Gets the command that makes the changes shown.</summary>
    IAsyncRelayCommand AcceptCommand { get; }

    /// <summary>Gets the command that drops the changes shown, or stops asking for them.</summary>
    IRelayCommand CancelCommand { get; }

    /// <summary>Gets the command that takes back the last change to the tree.</summary>
    IAsyncRelayCommand UndoCommand { get; }

    /// <summary>Gets the command that empties the tree.</summary>
    IAsyncRelayCommand ResetCommand { get; }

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
    private bool isFromRequest;
    private int listedVersion = -1;

    /// <summary>Initializes a new instance of the <see cref="DescriptorScreen"/> class.</summary>
    /// <param name="descriptors">Keeps the tree and describes games.</param>
    /// <param name="close">Leaves the screen.</param>
    public DescriptorScreen(IDescriptorService descriptors, Action close)
    {
        this.descriptors = descriptors;
        BackCommand = new RelayCommand(close);
        CreateCommand = new AsyncRelayCommand(cancellation => Propose(Request, cancellation), () => CanAsk && !HasTree);
        TrendsCommand = new AsyncRelayCommand(cancellation => Propose(string.Empty, cancellation), () => CanAsk && HasTree);
        RequestCommand = new AsyncRelayCommand(cancellation => Propose(Request, cancellation), () => CanAsk && HasTree && !string.IsNullOrWhiteSpace(Request));
        AddCommand = new RelayCommand(() => Open(null), () => HasTree && !HasChanges);
        AcceptCommand = new AsyncRelayCommand(Accept);
        CancelCommand = new RelayCommand(Cancel);
        UndoCommand = new AsyncRelayCommand(Undo, () => CanUndo && !HasChanges);
        ResetCommand = new AsyncRelayCommand(Reset, () => HasTree && !HasChanges);
        RedescribeCommand = new AsyncRelayCommand(() => Keep(() => descriptors.Redescribe()));
        descriptors.Changed += Follow;
        descriptors.Described += OnDescribed;
        Follow();
    }

    /// <inheritdoc />
    public event Action<DescriptorBranch>? Revealed;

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
    [NotifyPropertyChangedFor(nameof(IsCreating), nameof(IsRevising))]
    public partial bool HasTree { get; private set; }

    /// <inheritdoc />
    [ObservableProperty]
    public partial string Request { get; set; } = string.Empty;

    /// <inheritdoc />
    public bool IsCreating => !HasTree && !HasChanges && Form is null;

    /// <inheritdoc />
    public bool IsRevising => HasTree && !HasChanges && Form is null;

    /// <inheritdoc />
    [ObservableProperty]
    public partial bool IsProposing { get; private set; }

    /// <inheritdoc />
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsCreating), nameof(IsRevising))]
    public partial bool HasChanges { get; private set; }

    /// <inheritdoc />
    [ObservableProperty]
    public partial int AddedCount { get; private set; }

    /// <inheritdoc />
    [ObservableProperty]
    public partial int ChangedCount { get; private set; }

    /// <inheritdoc />
    [ObservableProperty]
    public partial int RemovedCount { get; private set; }

    /// <inheritdoc />
    [ObservableProperty]
    public partial string? Consequence { get; private set; }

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
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsCreating), nameof(IsRevising))]
    public partial IDescriptorForm? Form { get; private set; }

    /// <inheritdoc />
    public IRelayCommand BackCommand { get; }

    /// <inheritdoc />
    public IAsyncRelayCommand CreateCommand { get; }

    /// <inheritdoc />
    public IAsyncRelayCommand TrendsCommand { get; }

    /// <inheritdoc />
    public IAsyncRelayCommand RequestCommand { get; }

    /// <inheritdoc />
    public IRelayCommand AddCommand { get; }

    /// <inheritdoc />
    public IAsyncRelayCommand AcceptCommand { get; }

    /// <inheritdoc />
    public IRelayCommand CancelCommand { get; }

    /// <inheritdoc />
    public IAsyncRelayCommand UndoCommand { get; }

    /// <inheritdoc />
    public IAsyncRelayCommand ResetCommand { get; }

    /// <inheritdoc />
    public IAsyncRelayCommand RedescribeCommand { get; }

    private bool CanAsk => descriptors.IsOpen && !HasChanges && !IsProposing;

    /// <inheritdoc />
    public void Close()
    {
        descriptors.Changed -= Follow;
        descriptors.Described -= OnDescribed;
        StopAsking();
    }

    partial void OnRequestChanged(string value)
        => RequestCommand?.NotifyCanExecuteChanged();

    partial void OnIsProposingChanged(bool value)
        => Offered();

    private async Task Propose(string request, CancellationToken cancellation = default)
    {
        Form = null;
        IsProposing = true;
        Problem = null;
        try
        {
            IReadOnlyList<TreeChange> changes = await descriptors.Propose(request, cancellation);
            cancellation.ThrowIfCancellationRequested();
            isFromRequest = request.Length > 0;
            Offer(changes);
            if (changes.Count == 0)
            {
                Problem = "No changes suggested.";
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
        if (isFromRequest)
        {
            Request = string.Empty;
        }

        await Keep(() => descriptors.Accept(accepted, cancellation));
    }

    private void Cancel()
    {
        StopAsking();
        Offer([]);
    }

    private void StopAsking()
    {
        CreateCommand.Cancel();
        TrendsCommand.Cancel();
        RequestCommand.Cancel();
    }

    private async Task Undo(CancellationToken cancellation = default)
    {
        Form = null;
        await Keep(() => descriptors.Undo(cancellation));
    }

    private async Task Reset(CancellationToken cancellation = default)
    {
        StopAsking();
        Form = null;
        Problem = null;
        await Keep(() => descriptors.Reset(cancellation));
    }

    private void Open(Descriptor? edited)
        => Form = new DescriptorForm(descriptors, edited, CloseForm);

    private void CloseForm(string? category)
    {
        Form = null;
        if (category is not null && Branches.FirstOrDefault(x => x.Category == Shown(category)) is DescriptorBranch branch)
        {
            Revealed?.Invoke(branch);
        }
    }

    private void Offer(IReadOnlyList<TreeChange> changes)
    {
        proposed = changes;
        Form = null;
        HasChanges = changes.Count > 0;
        int affected = descriptors.Affected(changes);
        Consequence = affected == 0 ? null : string.Create(CultureInfo.InvariantCulture, $"{affected:N0} games will need redescribing.");
        List();
        Offered();
        if (HasChanges && Branches.FirstOrDefault(x => x.Descriptors.Any(line => line.Change != DescriptorChange.None)) is DescriptorBranch first)
        {
            Revealed?.Invoke(first);
        }
    }

    private void Offered()
    {
        CreateCommand.NotifyCanExecuteChanged();
        TrendsCommand.NotifyCanExecuteChanged();
        RequestCommand.NotifyCanExecuteChanged();
        AddCommand.NotifyCanExecuteChanged();
        UndoCommand.NotifyCanExecuteChanged();
        ResetCommand.NotifyCanExecuteChanged();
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

    // Updated in place, as listing the tree anew would send the user back to the top of it.
    private void OnDescribed(IReadOnlyList<uint> appIds)
    {
        foreach (IDescriptorLine line in Branches.SelectMany(x => x.Descriptors))
        {
            line.Detail = Detail(descriptors.Tree.Find(line.Id));
        }

        Follow();
    }

    private void Follow()
    {
        OnPropertyChanged(nameof(Provider));
        OnPropertyChanged(nameof(IsAllowed));
        IsDescribing = descriptors.IsRunning;
        HasTree = descriptors.Tree.Descriptors.Count > 0;
        Progress = Telling();
        if (!IsProposing && !HasChanges)
        {
            Problem = descriptors.Problem ?? Problem;
        }

        CanUndo = descriptors.CanUndo;
        int outdated = descriptors.OutdatedCount;
        Outdated = outdated == 0 ? null : string.Create(CultureInfo.InvariantCulture, $"{outdated:N0} games outdated");
        Offered();
        if (listedVersion != descriptors.Tree.Version)
        {
            List();
        }
    }

    private string Telling()
    {
        int waiting = descriptors.WaitingCount;
        if (descriptors.RunningCount > 0)
        {
            return string.Create(CultureInfo.InvariantCulture, $"Describing {descriptors.RunningCount:N0}, {waiting:N0} waiting");
        }

        return waiting == 0 ? "Nothing waiting"
            : string.Create(CultureInfo.InvariantCulture, $"{waiting:N0} waiting{(HasTree ? string.Empty : " for a tree")}");
    }

    // The tree as it is, with what the changes waiting would do marked on it, what they would take out included.
    private void List()
    {
        DescriptorTree tree = descriptors.Tree;
        listedVersion = tree.Version;
        DescriptorTree after = tree.Apply(proposed).Tree;
        Dictionary<int, int> merged = proposed.Where(x => x.Kind == TreeChangeKind.Merge).DistinctBy(x => x.Id).ToDictionary(x => x.Id, x => x.IntoId);
        List<(string Category, IDescriptorLine Line)> lines =
        [
            .. after.Descriptors.Select(x => (x.Category, Line(x, proposed.Count == 0 ? x : tree.Find(x.Id)))),
            .. tree.Descriptors.Where(x => after.Find(x.Id) is null)
                .Select(x => (x.Category, Removed(x, merged.TryGetValue(x.Id, out int into) ? after.Find(into) : null)))
        ];
        AddedCount = lines.Count(x => x.Line.IsAdded);
        ChangedCount = lines.Count(x => x.Line.IsChanged);
        RemovedCount = lines.Count(x => x.Line.IsRemoved);
        Branches = lines
            .GroupBy(x => x.Category)
            .OrderBy(x => x.Key, StringComparer.CurrentCultureIgnoreCase)
            .Select(x => new DescriptorBranch
            {
                Category = Shown(x.Key),
                Descriptors = x.Select(entry => entry.Line).OrderBy(line => line.Name, StringComparer.CurrentCultureIgnoreCase).ToList()
            })
            .ToList();
    }

    private IDescriptorLine Line(Descriptor descriptor, Descriptor? before)
    {
        List<string> changes = [];
        if (before is not null && before != descriptor)
        {
            if (before.Name != descriptor.Name)
            {
                changes.Add($"Renamed from {before.Name}");
            }

            if (before.Category != descriptor.Category)
            {
                changes.Add($"Moved from {Shown(before.Category)}");
            }

            if (before.Definition != descriptor.Definition)
            {
                changes.Add("Redefined");
            }
        }

        return new DescriptorLine
        {
            Id = descriptor.Id,
            Name = descriptor.Name,
            Definition = descriptor.Definition,
            OldDefinition = before is null || before.Definition == descriptor.Definition ? null : before.Definition,
            Change = before is null ? DescriptorChange.Added : changes.Count > 0 ? DescriptorChange.Changed : DescriptorChange.None,
            Mark = before is null ? "Added" : changes.Count > 0 ? string.Join(", ", changes) : null,
            Detail = before is null ? string.Empty : Detail(before),
            CanEdit = proposed.Count == 0,
            EditCommand = new RelayCommand(() => Open(descriptors.Tree.Find(descriptor.Id)))
        };
    }

    private IDescriptorLine Removed(Descriptor descriptor, Descriptor? into)
        => new DescriptorLine
        {
            Id = descriptor.Id,
            Name = descriptor.Name,
            Definition = descriptor.Definition,
            Change = DescriptorChange.Removed,
            Mark = into is null ? "Removed" : $"Merged into {into.Name}",
            Detail = Detail(descriptor),
            EditCommand = new RelayCommand(() => { }, () => false)
        };

    private string Detail(Descriptor? descriptor)
    {
        if (descriptor is null)
        {
            return string.Empty;
        }

        // A count of none says nothing before games have been described.
        int games = descriptors.Count(descriptor.Id);
        string count = games == 0 ? string.Empty : string.Create(CultureInfo.InvariantCulture, $"{games:N0}");
        string kind = descriptor.Kind == DescriptorKind.Judgment ? "judgment" : string.Empty;
        return string.Join(", ", new[] { kind, count }.Where(x => x.Length > 0));
    }

    private string Shown(string category)
        => category.Replace("/", " / ", StringComparison.Ordinal);
}
