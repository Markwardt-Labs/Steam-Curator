namespace Markwardt.SteamCurator;

/// <summary>A descriptor as the taste screen lists it, marked with what proposed changes would do to it.</summary>
internal interface IDescriptorLine : INotifyPropertyChanged
{
    /// <summary>Gets its number.</summary>
    int Id { get; }

    /// <summary>Gets its name, as it would be.</summary>
    string Name { get; }

    /// <summary>Gets what a game must have for it to apply, as it would be.</summary>
    string Definition { get; }

    /// <summary>Gets the meaning it would no longer have, or null if that stays.</summary>
    string? OldDefinition { get; }

    /// <summary>Gets what would happen to it, in words, and how it fared where it was tried on games, or null for nothing.</summary>
    string? Mark { get; }

    /// <summary>Gets which broader descriptor it is a finer kind of, as it would be, or null for none.</summary>
    string? Broader { get; }

    /// <summary>Gets what would happen to it.</summary>
    DescriptorChange Change { get; }

    /// <summary>Gets whether it would be added.</summary>
    bool IsAdded { get; }

    /// <summary>Gets whether it would be changed.</summary>
    bool IsChanged { get; }

    /// <summary>Gets whether it would be taken out.</summary>
    bool IsRemoved { get; }

    /// <summary>Gets whether it can be edited, which it cannot while changes wait to be accepted.</summary>
    bool CanEdit { get; }

    /// <summary>Gets how much it is liked or disliked, from -100 to 100.</summary>
    int Score { get; }

    /// <summary>Gets <see cref="Score"/> with its sign.</summary>
    string ScoreText { get; }

    /// <summary>Gets whether it is liked.</summary>
    bool IsPositive { get; }

    /// <summary>Gets whether it is disliked.</summary>
    bool IsNegative { get; }

    /// <summary>Gets how strongly it is coloured for its score, from 0 to 1.</summary>
    double Tint { get; }

    /// <summary>Gets whether <see cref="Score"/> was set by hand.</summary>
    bool IsSetByHand { get; }

    /// <summary>Gets or sets whether the AI may not change it.</summary>
    bool IsLocked { get; set; }

    /// <summary>Gets what <see cref="LockCommand"/> would do, in a word.</summary>
    string LockText { get; }

    /// <summary>Gets the command that edits it.</summary>
    IRelayCommand EditCommand { get; }

    /// <summary>Gets the command that locks it, or unlocks it if it is locked.</summary>
    IAsyncRelayCommand LockCommand { get; }

    /// <summary>Gets whether there is a change suggested to it that can be left out.</summary>
    bool CanLeaveOut { get; }

    /// <summary>Gets the command that drops the changes suggested to it, keeping the others.</summary>
    IRelayCommand? LeaveOutCommand { get; }
}

/// <inheritdoc cref="IDescriptorLine" />
internal sealed partial class DescriptorLine : ObservableObject, IDescriptorLine
{
    // Most scores are small, so the faintest colour must already be told from none, and the strongest leave the text readable.
    private readonly double faintest = 0.08;
    private readonly double strongest = 0.32;
    private readonly NotePreference preference = new();

    /// <inheritdoc />
    public required int Id { get; init; }

    /// <inheritdoc />
    public required string Name { get; init; }

    /// <inheritdoc />
    public required string Definition { get; init; }

    /// <inheritdoc />
    public string? OldDefinition { get; init; }

    /// <inheritdoc />
    public string? Mark { get; init; }

    /// <inheritdoc />
    public string? Broader { get; init; }

    /// <inheritdoc />
    public DescriptorChange Change { get; init; }

    /// <inheritdoc />
    public bool IsAdded => Change == DescriptorChange.Added;

    /// <inheritdoc />
    public bool IsChanged => Change == DescriptorChange.Changed;

    /// <inheritdoc />
    public bool IsRemoved => Change == DescriptorChange.Removed;

    /// <inheritdoc />
    public bool CanEdit { get; init; }

    /// <inheritdoc />
    public int Score { get; init; }

    /// <inheritdoc />
    public string ScoreText => preference.Text(Score);

    /// <inheritdoc />
    public bool IsPositive => Score > 0;

    /// <inheritdoc />
    public bool IsNegative => Score < 0;

    /// <inheritdoc />
    public double Tint => Score == 0 ? 0 : faintest + ((strongest - faintest) * Math.Abs(Score) / 100);

    /// <inheritdoc />
    public bool IsSetByHand { get; init; }

    /// <inheritdoc />
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(LockText))]
    public partial bool IsLocked { get; set; }

    /// <inheritdoc />
    public string LockText => IsLocked ? "Unlock" : "Lock";

    /// <inheritdoc />
    public required IRelayCommand EditCommand { get; init; }

    /// <inheritdoc />
    public required IAsyncRelayCommand LockCommand { get; init; }

    /// <inheritdoc />
    public bool CanLeaveOut => LeaveOutCommand is not null;

    /// <inheritdoc />
    public IRelayCommand? LeaveOutCommand { get; init; }
}
