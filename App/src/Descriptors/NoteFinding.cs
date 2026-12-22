namespace Markwardt.SteamCurator;

/// <summary>One thing the AI read in a note.</summary>
internal sealed record NoteFinding
{
    /// <summary>Gets the descriptor that says it, or zero if the tree has none.</summary>
    public int DescriptorId { get; init; }

    /// <summary>Gets the descriptor to add for it, or null if the tree has one.</summary>
    public TreeChange? Added { get; init; }

    /// <summary>Gets whether the user likes it.</summary>
    public required bool IsLiked { get; init; }
}
