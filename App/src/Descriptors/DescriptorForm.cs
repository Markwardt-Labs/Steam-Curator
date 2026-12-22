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

    /// <summary>Gets or sets whether how much it is liked is set by hand, in place of what the notes say.</summary>
    bool IsScoreSet { get; set; }

    /// <summary>Gets or sets the score in steps of a sixth of 100, from -6 to 6, each what one liked note is worth.</summary>
    double ScoreStep { get; set; }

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
        noteScore = edited is null ? 0 : descriptors.NoteScores.GetValueOrDefault(edited.Id);
        wasSet = edited is not null && descriptors.SetScores.TryGetValue(edited.Id, out int set) ? set : null;
        IsScoreSet = wasSet is not null;
        ScoreStep = Step(wasSet ?? noteScore);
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
    [NotifyPropertyChangedFor(nameof(ScoreText))]
    public partial bool IsScoreSet { get; set; }

    /// <inheritdoc />
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ScoreText))]
    public partial double ScoreStep { get; set; }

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

    partial void OnIsScoreSetChanged(bool value)
    {
        // Back to the notes, the slider shows what they say.
        if (!value)
        {
            ScoreStep = Step(noteScore);
        }
    }

    private double Step(int score)
        => Math.Round(score * 6 / 100d, MidpointRounding.AwayFromZero);

    // A score left where it was is kept exactly, even one the steps cannot say.
    private int Chosen()
        => wasSet is int set && ScoreStep == Step(set) ? set : (int)Math.Round(ScoreStep * 100 / 6, MidpointRounding.AwayFromZero);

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
            return [new() { Kind = TreeChangeKind.Add, Name = name, Definition = definition, DescriptorKind = kind }];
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

        return changes;
    }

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
