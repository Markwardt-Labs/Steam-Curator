namespace Markwardt.SteamCurator;

/// <summary>A change to the tree of descriptors.</summary>
internal sealed record TreeChange
{
    /// <summary>Gets what the change does.</summary>
    public required TreeChangeKind Kind { get; init; }

    /// <summary>Gets the descriptor changed, which is not used when adding.</summary>
    public int Id { get; init; }

    /// <summary>Gets the descriptor merged into, when merging.</summary>
    public int IntoId { get; init; }

    /// <summary>Gets the name, when adding or renaming.</summary>
    public string Name { get; init; } = string.Empty;

    /// <summary>Gets the meaning, when adding or redefining.</summary>
    public string Definition { get; init; } = string.Empty;

    /// <summary>Gets the branch, when adding or moving.</summary>
    public string Category { get; init; } = string.Empty;

    /// <summary>Gets the sort of descriptor, when adding.</summary>
    public DescriptorKind DescriptorKind { get; init; }

    /// <summary>Gets whether an added descriptor is about sexual content.</summary>
    public bool IsSexual { get; init; }
}
