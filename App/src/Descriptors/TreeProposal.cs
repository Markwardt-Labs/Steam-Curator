namespace Markwardt.SteamCurator;

/// <summary>Changes to the tree suggested by the AI, not yet made.</summary>
internal sealed record TreeProposal
{
    /// <summary>Gets the changes.</summary>
    public IReadOnlyList<TreeChange> Changes { get; init; } = [];

    /// <summary>Gets why they could not be tried on games, or null.</summary>
    public string? Problem { get; init; }
}
