namespace Markwardt.SteamCurator;

/// <summary>A game suggested to the user.</summary>
internal sealed record Recommendation
{
    /// <summary>Gets the suggested game.</summary>
    public required StoreGame Game { get; init; }

    /// <summary>Gets the names of the appraised games it is similar to, the one that counted most first.</summary>
    public required IReadOnlyList<string> SimilarTo { get; init; }

    /// <summary>Gets whether the game was also found for having tags the user likes.</summary>
    public bool IsFromTags { get; init; }

    /// <summary>Gets how likely the user is to enjoy it, going by everything but its descriptors, by which the suggestions are ordered.</summary>
    public double Score { get; init; }

    /// <summary>Gets whether it was found only by its descriptors.</summary>
    public bool IsFromDescriptors { get; init; }
}
