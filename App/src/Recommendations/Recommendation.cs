namespace Markwardt.SteamCurator;

/// <summary>A game suggested to the user.</summary>
internal sealed record Recommendation
{
    /// <summary>Gets the suggested game.</summary>
    public required StoreGame Game { get; init; }

    /// <summary>Gets the names of the added games it is similar to, the one that counted most first.</summary>
    public required IReadOnlyList<string> SimilarTo { get; init; }

    /// <summary>Gets how likely the user is to enjoy it, going by everything but its descriptors, by which undescribed games are ordered.</summary>
    public double Score { get; init; }

    /// <summary>Gets what speaks for it besides its reviews and descriptors, which counts a little once it is ordered by them.</summary>
    public double Merit { get; init; }

    /// <summary>Gets whether it was found only by its descriptors.</summary>
    public bool IsFromDescriptors { get; init; }

    /// <summary>Gets whether it was found only by searching the store for the tags of a group's games.</summary>
    public bool IsFromSearch { get; init; }

    /// <summary>Gets whether it was found only as similar to games that had already matched a group by their descriptors.</summary>
    public bool IsFromMatches { get; init; }

    /// <summary>Gets which group's turn listed it, the first being zero.</summary>
    public int Group { get; init; }
}
