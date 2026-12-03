namespace Markwardt.SteamCurator;

/// <summary>What a search for recommendations found.</summary>
internal sealed record RecommendationResult
{
    /// <summary>Gets the suggested games, best first.</summary>
    public required IReadOnlyList<Recommendation> Games { get; init; }

    /// <summary>Gets how many appraised games the suggestions were drawn from.</summary>
    public required int SeedCount { get; init; }

    /// <summary>Gets what went wrong for some of those games, or null if nothing did.</summary>
    public string? Problem { get; init; }
}
