namespace Markwardt.SteamCurator;

/// <summary>What a search for recommendations found.</summary>
internal sealed record RecommendationResult
{
    /// <summary>Gets the suggested games, best first.</summary>
    public required IReadOnlyList<Recommendation> Games { get; init; }

    /// <summary>Gets how many appraised games the suggestions were drawn from.</summary>
    public required int SeedCount { get; init; }

    /// <summary>Gets the tags the user's games lean most toward liking, the strongest first.</summary>
    public IReadOnlyList<TagLean> LikedTags { get; init; } = [];

    /// <summary>Gets the tags the user's games lean most toward disliking, the strongest first.</summary>
    public IReadOnlyList<TagLean> DislikedTags { get; init; } = [];

    /// <summary>Gets what went wrong for some of those games, or null if nothing did.</summary>
    public string? Problem { get; init; }

    /// <summary>Gets the games drawn from.</summary>
    public IReadOnlyList<uint> Seeds { get; init; } = [];

    /// <summary>Gets the store tags of each seed.</summary>
    public IReadOnlyList<IReadOnlyList<int>> SeedTags { get; init; } = [];

    /// <summary>Gets what the user appraised games.</summary>
    public IReadOnlyDictionary<uint, Appraisal> Appraisals { get; init; } = new Dictionary<uint, Appraisal>();

    /// <summary>Gets those of the games drawn from that the user added by hand.</summary>
    public IReadOnlyList<uint> PickedSeeds { get; init; } = [];
}
