namespace Markwardt.SteamCurator;

/// <summary>A game suggested to the user.</summary>
internal sealed record Recommendation
{
    /// <summary>Gets the suggested game.</summary>
    public required StoreGame Game { get; init; }

    /// <summary>Gets the names of the appraised games it is similar to, the one that counted most first.</summary>
    public required IReadOnlyList<string> SimilarTo { get; init; }
}
