namespace Markwardt.SteamCurator;

/// <summary>Where the user adds a descriptor by hand, or changes or deletes one.</summary>
internal interface IDescriptorForm : INotifyPropertyChanged
{
    /// <summary>Gets what is being done.</summary>
    string Title { get; }

    /// <summary>Gets or sets the name.</summary>
    string Name { get; set; }

    /// <summary>Gets or sets what a game must have for it to apply.</summary>
    string Definition { get; set; }

    /// <summary>Gets or sets whether it says how well a game does something, which is only chosen when adding.</summary>
    bool IsJudgment { get; set; }

    /// <summary>Gets what can be chosen as the broader descriptor this is a finer kind of, the first being none.</summary>
    IReadOnlyList<string> Broaders { get; }

    /// <summary>Gets or sets the one of <see cref="Broaders"/> chosen.</summary>
    string Broader { get; set; }

    /// <summary>Gets or sets whether how much it is liked is set by hand, in place of what the notes say.</summary>
    bool IsScoreSet { get; set; }

    /// <summary>Gets or sets the score on the slider, from -100 to 100, which the user moves in tens.</summary>
    double SliderScore { get; set; }

    /// <summary>Gets the score that saving would leave it with, with its sign.</summary>
    string ScoreText { get; }

    /// <summary>Gets whether a descriptor is being added.</summary>
    bool IsNew { get; }

    /// <summary>Gets why it could not be saved, or null.</summary>
    string? Problem { get; }

    /// <summary>Gets the command that keeps it.</summary>
    IAsyncRelayCommand SaveCommand { get; }

    /// <summary>Gets the command that deletes it.</summary>
    IAsyncRelayCommand DeleteCommand { get; }

    /// <summary>Gets the command that leaves the tree as it is.</summary>
    IRelayCommand CancelCommand { get; }
}

/// <inheritdoc cref="IDescriptorForm" />
internal sealed partial class DescriptorForm : ObservableObject, IDescriptorForm
{
    private readonly IDescriptorService descriptors;
    private readonly Descriptor? edited;
    private readonly Action<int?> close;
    private readonly NotePreference preference = new();
    private readonly string noBroader = "None";
    private readonly string wasUnder;
    private readonly int? wasSet;
    private readonly int noteScore;

    /// <summary>Initializes a new instance of the <see cref="DescriptorForm"/> class.</summary>
    /// <param name="descriptors">Keeps the tree.</param>
    /// <param name="edited">The descriptor to change, or null to add one.</param>
    /// <param name="close">Leaves the form, given the number of the descriptor kept, or null if none was.</param>
    public DescriptorForm(IDescriptorService descriptors, Descriptor? edited, Action<int?> close)
    {
        this.descriptors = descriptors;
        this.edited = edited;
        this.close = close;
        Name = edited?.Name ?? string.Empty;
        Definition = edited?.Definition ?? string.Empty;
        IsJudgment = edited?.Kind == DescriptorKind.Judgment;
        wasUnder = edited is null ? noBroader : descriptors.Tree.Find(edited.Broader)?.Name ?? noBroader;
        Broaders = Offered();
        Broader = wasUnder;
        noteScore = edited is null ? 0 : descriptors.NoteScores.GetValueOrDefault(edited.Id);
        wasSet = edited is not null && descriptors.SetScores.TryGetValue(edited.Id, out int set) ? set : null;
        IsScoreSet = wasSet is not null;
        SliderScore = wasSet ?? noteScore;
        SaveCommand = new AsyncRelayCommand(Save);
        DeleteCommand = new AsyncRelayCommand(Delete);
        CancelCommand = new RelayCommand(() => close(null));
    }

    /// <inheritdoc />
    public string Title => IsNew ? "ADD DESCRIPTOR" : "EDIT DESCRIPTOR";

    /// <inheritdoc />
    [ObservableProperty]
    public partial string Name { get; set; } = string.Empty;

    /// <inheritdoc />
    [ObservableProperty]
    public partial string Definition { get; set; } = string.Empty;

    /// <inheritdoc />
    [ObservableProperty]
    public partial bool IsJudgment { get; set; }

    /// <inheritdoc />
    [ObservableProperty]
    public partial IReadOnlyList<string> Broaders { get; private set; } = [];

    /// <inheritdoc />
    [ObservableProperty]
    public partial string Broader { get; set; } = string.Empty;

    /// <inheritdoc />
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ScoreText))]
    public partial bool IsScoreSet { get; set; }

    /// <inheritdoc />
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ScoreText))]
    public partial double SliderScore { get; set; }

    /// <inheritdoc />
    public string ScoreText => preference.Text(IsScoreSet ? Chosen() : noteScore);

    /// <inheritdoc />
    public bool IsNew => edited is null;

    /// <inheritdoc />
    [ObservableProperty]
    public partial string? Problem { get; private set; }

    /// <inheritdoc />
    public IAsyncRelayCommand SaveCommand { get; }

    /// <inheritdoc />
    public IAsyncRelayCommand DeleteCommand { get; }

    /// <inheritdoc />
    public IRelayCommand CancelCommand { get; }

    // Content goes under content and a judgment under a judgment.
    partial void OnIsJudgmentChanged(bool value)
    {
        Broaders = Offered();
        Broader = Broaders.Contains(Broader) ? Broader : noBroader;
    }

    // Those of its own kind, but for itself and what is a finer kind of it.
    private IReadOnlyList<string> Offered()
    {
        Dictionary<int, Descriptor> known = descriptors.Tree.Descriptors.ToDictionary(x => x.Id);
        DescriptorKind kind = IsJudgment ? DescriptorKind.Judgment : DescriptorKind.Content;
        return
        [
            noBroader,
            .. descriptors.Tree.Descriptors.Where(x => x.Kind == kind && x.Id != edited?.Id && (edited is null || !known.Ancestors(x.Id).Contains(edited.Id)))
                .Select(x => x.Name)
                .Order(StringComparer.CurrentCultureIgnoreCase)
        ];
    }

    partial void OnIsScoreSetChanged(bool value)
    {
        // A score of the user's own starts on the ten nearest what the notes say, which the slider shows when it is not set.
        SliderScore = value ? Math.Round(noteScore / 10d, MidpointRounding.AwayFromZero) * 10 : noteScore;
    }

    private int Chosen()
        => (int)Math.Round(SliderScore, MidpointRounding.AwayFromZero);

    private async Task Save(CancellationToken cancellation = default)
    {
        // A box cleared by hand can give null.
        string name = (Name ?? string.Empty).Trim();
        string definition = (Definition ?? string.Empty).Trim();
        if (name.Length == 0 || definition.Length == 0)
        {
            Problem = "Enter a name and a definition.";
        }
        else if (descriptors.Tree.Descriptors.Any(x => x.Id != edited?.Id && x.Name.Equals(name, StringComparison.OrdinalIgnoreCase)))
        {
            Problem = "That name is taken.";
        }
        else if (edited is not null && descriptors.Tree.Find(edited.Id) is null)
        {
            Problem = "It is no longer in the tree.";
        }
        else
        {
            await Make(Changes(name, definition), () => descriptors.Tree.Descriptors.FirstOrDefault(x => x.Name == name)?.Id, KeepScore, cancellation);
        }
    }

    private async Task Delete(CancellationToken cancellation = default)
    {
        if (edited is not null)
        {
            await Make([new() { Kind = TreeChangeKind.Remove, Id = edited.Id }], () => null, null, cancellation);
        }
    }

    // Only what the user changed, so that nothing changed meanwhile is put back.
    private List<TreeChange> Changes(string name, string definition)
    {
        if (edited is null)
        {
            DescriptorKind kind = IsJudgment ? DescriptorKind.Judgment : DescriptorKind.Content;
            return [new() { Kind = TreeChangeKind.Add, Name = name, Definition = definition, DescriptorKind = kind, Broader = Under() }];
        }

        List<TreeChange> changes = [];
        if (name != edited.Name)
        {
            changes.Add(new() { Kind = TreeChangeKind.Rename, Id = edited.Id, Name = name });
        }

        if (definition != edited.Definition)
        {
            changes.Add(new() { Kind = TreeChangeKind.Redefine, Id = edited.Id, Definition = definition });
        }

        // A list cleared of what was chosen can give null.
        if (Broader is not null && Broader != wasUnder)
        {
            changes.Add(new() { Kind = TreeChangeKind.Link, Id = edited.Id, Broader = Under() });
        }

        return changes;
    }

    private string Under()
        => Broader is null || Broader == noBroader ? string.Empty : Broader;

    private async Task KeepScore(int descriptorId, CancellationToken cancellation = default)
    {
        int? wanted = IsScoreSet ? Chosen() : null;
        if (wanted != wasSet)
        {
            await descriptors.SetScore(descriptorId, wanted, cancellation);
        }
    }

    private async Task Make(IReadOnlyList<TreeChange> changes, Func<int?> kept, Func<int, CancellationToken, Task>? then, CancellationToken cancellation = default)
    {
        try
        {
            await descriptors.Accept(changes, cancellation);
            int? number = kept();
            if (then is not null && number is int added)
            {
                await then(added, cancellation);
            }

            close(number);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or InvalidDataException)
        {
            Problem = $"That could not be saved. {exception.Message}";
        }
    }
}
