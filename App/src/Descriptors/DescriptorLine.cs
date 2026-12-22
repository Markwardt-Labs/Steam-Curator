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

    /// <summary>Gets what would happen to it, in words, or null for nothing.</summary>
    string? Mark { get; }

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

    /// <summary>Gets or sets how many games have it, and whether it is a judgment.</summary>
    string Detail { get; set; }

    /// <summary>Gets the command that edits it.</summary>
    IRelayCommand EditCommand { get; }
}

/// <inheritdoc cref="IDescriptorLine" />
internal sealed partial class DescriptorLine : ObservableObject, IDescriptorLine
{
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
    [ObservableProperty]
    public partial string Detail { get; set; } = string.Empty;

    /// <inheritdoc />
    public required IRelayCommand EditCommand { get; init; }
}
