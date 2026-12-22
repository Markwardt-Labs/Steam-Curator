namespace Markwardt.SteamCurator;

/// <summary>A branch of the descriptor tree as the taste screen lists it.</summary>
internal sealed record DescriptorBranch
{
    /// <summary>Gets the branch, from the root.</summary>
    public required string Category { get; init; }

    /// <summary>Gets the descriptors directly under it.</summary>
    public required IReadOnlyList<IDescriptorLine> Descriptors { get; init; }
}
