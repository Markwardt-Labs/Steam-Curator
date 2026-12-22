namespace Markwardt.SteamCurator;

/// <summary>What the AI is told of the user's games when it changes the tree.</summary>
internal sealed record TreeEvidence
{
    /// <summary>Gets the games the user has judged, dismissed or tracked: the name of each with what the user said of it.</summary>
    public IReadOnlyList<(string Name, string Verdict, string Summary)> Games { get; init; } = [];

    /// <summary>Gets what the user wrote of games.</summary>
    public IReadOnlyList<(string Name, string Liked, string Disliked)> Notes { get; init; } = [];
}
