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

    /// <summary>
    /// Gets every descriptor in the order listed, marked with the changes waiting to be accepted: the liked, then the
    /// disliked, then the rest.
    /// </summary>
    IReadOnlyList<IDescriptorLine> Lines { get; }

    /// <summary>Gets those the notes like, the most liked first.</summary>
    IReadOnlyList<IDescriptorLine> Positive { get; }

    /// <summary>Gets those the notes dislike, the most disliked first.</summary>
    IReadOnlyList<IDescriptorLine> Negative { get; }

    /// <summary>Gets those the notes neither like nor dislike, by name.</summary>
    IReadOnlyList<IDescriptorLine> Neutral { get; }

    /// <summary>
    /// Gets the rows listed: the liked and the disliked side by side under their headings, then the rest, two to a row.
    /// </summary>
    IReadOnlyList<DescriptorRow> Rows { get; }

    /// <summary>Gets the form a descriptor is added or edited in, or null when none is open.</summary>
    IDescriptorForm? Form { get; }

    /// <summary>Raised with the row of a descriptor to bring into sight.</summary>
    event Action<DescriptorRow>? Revealed;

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

    /// <summary>Lists the descriptors anew if the notes have come to like or dislike them more or less.</summary>
    void Rank();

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
    private IReadOnlyDictionary<int, int> listedScores = new Dictionary<int, int>();
    private HashSet<int> listedSet = [];

    /// <summary>Initializes a new instance of the <see cref="DescriptorScreen"/> class.</summary>
    /// <param name="descriptors">Keeps the tree and describes games.</param>
    public DescriptorScreen(IDescriptorService descriptors)
    {
        this.descriptors = descriptors;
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
    public event Action<DescriptorRow>? Revealed;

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
    public partial IReadOnlyList<IDescriptorLine> Lines { get; private set; } = [];

    /// <inheritdoc />
    [ObservableProperty]
    public partial IReadOnlyList<IDescriptorLine> Positive { get; private set; } = [];

    /// <inheritdoc />
    [ObservableProperty]
    public partial IReadOnlyList<IDescriptorLine> Negative { get; private set; } = [];

    /// <inheritdoc />
    [ObservableProperty]
    public partial IReadOnlyList<IDescriptorLine> Neutral { get; private set; } = [];

    /// <inheritdoc />
    [ObservableProperty]
    public partial IReadOnlyList<DescriptorRow> Rows { get; private set; } = [];

    /// <inheritdoc />
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsCreating), nameof(IsRevising))]
    public partial IDescriptorForm? Form { get; private set; }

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
    public void Rank()
    {
        IReadOnlyDictionary<int, int> scores = descriptors.Scores;
        if (scores.Count != listedScores.Count || scores.Any(x => listedScores.GetValueOrDefault(x.Key) != x.Value) || !listedSet.SetEquals(descriptors.SetScores.Keys))
        {
            List();
        }
    }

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
            TreeProposal proposal = await descriptors.Propose(request, cancellation);
            cancellation.ThrowIfCancellationRequested();
            isFromRequest = request.Length > 0;
            Offer(proposal.Changes);
            Problem = proposal.Changes.Count == 0 ? "No changes suggested." : proposal.Problem;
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
        Problem = null;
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
        Problem = null;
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

    private void CloseForm(int? id)
    {
        Form = null;
        Reveal(x => x.Id == id);
    }

    private void Reveal(Func<IDescriptorLine, bool> wanted)
    {
        if (Rows.FirstOrDefault(x => (x.Left is IDescriptorLine left && wanted(left)) || (x.Right is IDescriptorLine right && wanted(right))) is DescriptorRow row)
        {
            Revealed?.Invoke(row);
        }
    }

    // Changes to a descriptor are told by its number, and one to be added, which has none yet, by its name.
    private bool IsAbout(TreeChange change, Descriptor descriptor, bool isAdded)
        => isAdded
            ? change.Kind == TreeChangeKind.Add && change.Name.Trim().Equals(descriptor.Name, StringComparison.OrdinalIgnoreCase)
            : change.Kind != TreeChangeKind.Add && change.Id == descriptor.Id;

    private void LeaveOut(Descriptor descriptor, bool isAdded)
        => Offer(proposed.Where(x => !IsAbout(x, descriptor, isAdded)).ToList(), false);

    private IRelayCommand? Leaving(Descriptor descriptor, bool isAdded)
        => proposed.Any(x => IsAbout(x, descriptor, isAdded)) ? new RelayCommand(() => LeaveOut(descriptor, isAdded)) : null;

    private string? Trial(Descriptor descriptor, bool isAdded)
    {
        if (proposed.FirstOrDefault(x => x.Trial is not null && IsAbout(x, descriptor, isAdded))?.Trial is not DescriptorTrial trial)
        {
            return null;
        }

        string fits = string.Create(CultureInfo.InvariantCulture, $"fits {trial.Fits:N0} of {trial.Checked:N0} games");
        string split = trial.Wanted + trial.Unwanted == 0 ? string.Empty : string.Create(CultureInfo.InvariantCulture, $" ({trial.Wanted:N0} wanted, {trial.Unwanted:N0} unwanted)");
        return $"{fits}{split}{(trial.Alike is null ? string.Empty : $", same games as {trial.Alike}")}";
    }

    private void Offer(IReadOnlyList<TreeChange> changes, bool isRevealed = true)
    {
        proposed = changes;
        Form = null;
        HasChanges = changes.Count > 0;
        int affected = descriptors.Affected(changes);
        Consequence = affected == 0 ? null : string.Create(CultureInfo.InvariantCulture, $"{affected:N0} games will need redescribing.");
        List();
        Offered();
        if (HasChanges && isRevealed)
        {
            Reveal(x => x.Change != DescriptorChange.None);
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

    private void OnDescribed(IReadOnlyList<uint> appIds)
        => Follow();

    private void Follow()
    {
        OnPropertyChanged(nameof(Provider));
        OnPropertyChanged(nameof(IsAllowed));
        HasTree = descriptors.Tree.Descriptors.Count > 0;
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
        else
        {
            // Only when a score moves, as listing anew for every game described would be wasted.
            Rank();
        }

        foreach (IDescriptorLine line in Lines)
        {
            line.IsLocked = descriptors.Locked.Contains(line.Id);
        }
    }

    // The tree as it is, with what the changes waiting would do marked on it, what they would take out included.
    private void List()
    {
        DescriptorTree tree = descriptors.Tree;
        listedVersion = tree.Version;
        listedScores = descriptors.Scores;
        listedSet = [.. descriptors.SetScores.Keys];
        DescriptorTree after = tree.Apply(proposed).Tree;
        Dictionary<int, int> merged = proposed.Where(x => x.Kind == TreeChangeKind.Merge).DistinctBy(x => x.Id).ToDictionary(x => x.Id, x => x.IntoId);
        List<IDescriptorLine> lines =
        [
            .. after.Descriptors.Select(x => Line(x, proposed.Count == 0 ? x : tree.Find(x.Id), tree, after)),
            .. tree.Descriptors.Where(x => after.Find(x.Id) is null)
                .Select(x => Removed(x, merged.TryGetValue(x.Id, out int into) ? after.Find(into) : null))
        ];
        AddedCount = lines.Count(x => x.IsAdded);
        ChangedCount = lines.Count(x => x.IsChanged);
        RemovedCount = lines.Count(x => x.IsRemoved);
        Positive = Ordered(lines.Where(x => x.IsPositive));
        Negative = Ordered(lines.Where(x => x.IsNegative));
        Neutral = Ordered(lines.Where(x => x.Score == 0));
        Lines = [.. Positive, .. Negative, .. Neutral];
        Rows = Arranged();
    }

    // What the user set by hand first, then the strongest.
    private List<IDescriptorLine> Ordered(IEnumerable<IDescriptorLine> lines)
        => lines.OrderByDescending(x => x.IsSetByHand)
            .ThenByDescending(x => Math.Abs(x.Score))
            .ThenBy(x => x.Name, StringComparer.CurrentCultureIgnoreCase)
            .ToList();

    private List<DescriptorRow> Arranged()
    {
        List<DescriptorRow> rows = Enumerable.Range(0, Math.Max(Positive.Count, Negative.Count))
            .Select(i => new DescriptorRow
            {
                LeftHeading = i == 0 ? "POSITIVE" : null,
                RightHeading = i == 0 ? "NEGATIVE" : null,
                Left = Positive.ElementAtOrDefault(i),
                Right = Negative.ElementAtOrDefault(i)
            })
            .ToList();
        rows.AddRange(Neutral.Chunk(2).Select((pair, i) => new DescriptorRow
        {
            LeftHeading = i == 0 ? "NEUTRAL" : null,
            Left = pair[0],
            Right = pair.ElementAtOrDefault(1)
        }));
        return rows;
    }

    private IDescriptorLine Line(Descriptor descriptor, Descriptor? before, DescriptorTree tree, DescriptorTree after)
    {
        List<string> changes = [];
        if (before is not null && before != descriptor)
        {
            if (before.Name != descriptor.Name)
            {
                changes.Add($"Renamed from {before.Name}");
            }

            if (before.Definition != descriptor.Definition)
            {
                changes.Add("Redefined");
            }

            if (before.Broader != descriptor.Broader)
            {
                changes.Add(after.Find(descriptor.Broader) is Descriptor now ? $"Now under {now.Name}" : $"No longer under {tree.Find(before.Broader)?.Name}");
            }
        }

        bool isAdded = before is null;
        string? mark = isAdded ? "Added" : changes.Count > 0 ? string.Join(", ", changes) : null;
        if (mark is not null && Trial(descriptor, isAdded) is string trial)
        {
            mark = $"{mark}, {trial}";
        }

        return new DescriptorLine
        {
            Id = descriptor.Id,
            Name = descriptor.Name,
            Definition = descriptor.Definition,
            OldDefinition = before is null || before.Definition == descriptor.Definition ? null : before.Definition,
            Broader = after.Find(descriptor.Broader) is Descriptor broader ? $"Under {broader.Name}" : null,
            Change = isAdded ? DescriptorChange.Added : changes.Count > 0 ? DescriptorChange.Changed : DescriptorChange.None,
            Mark = mark,
            LeaveOutCommand = proposed.Count == 0 ? null : Leaving(descriptor, isAdded),
            Score = listedScores.GetValueOrDefault(descriptor.Id),
            IsSetByHand = listedSet.Contains(descriptor.Id),
            IsLocked = descriptors.Locked.Contains(descriptor.Id),
            CanEdit = proposed.Count == 0,
            EditCommand = new RelayCommand(() => Open(descriptors.Tree.Find(descriptor.Id))),
            LockCommand = new AsyncRelayCommand(() => Keep(() => descriptors.Lock(descriptor.Id, !descriptors.Locked.Contains(descriptor.Id))))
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
            LeaveOutCommand = Leaving(descriptor, false),
            Score = listedScores.GetValueOrDefault(descriptor.Id),
            IsSetByHand = listedSet.Contains(descriptor.Id),
            EditCommand = new RelayCommand(() => { }, () => false),
            LockCommand = new AsyncRelayCommand(() => Task.CompletedTask, () => false)
        };
}
