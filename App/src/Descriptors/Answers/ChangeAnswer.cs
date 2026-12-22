namespace Markwardt.SteamCurator;

/// <summary>The AI's answer to being asked to revise the tree.</summary>
internal sealed record ChangeAnswer
{
    /// <summary>Gets the changes.</summary>
    public ProposedChange[]? Changes { get; init; }
}
