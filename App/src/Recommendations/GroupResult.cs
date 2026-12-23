namespace Markwardt.SteamCurator;

/// <summary>What one seed group found.</summary>
internal sealed record GroupResult
{
    /// <summary>Gets the suggested games, best first.</summary>
    public required IReadOnlyList<Recommendation> Games { get; init; }

    /// <summary>Gets the games drawn from, the added ones first.</summary>
    public IReadOnlyList<uint> Seeds { get; init; } = [];

    /// <summary>Gets those of the games drawn from that the user added.</summary>
    public IReadOnlyList<uint> Added { get; init; } = [];

    /// <summary>Gets the store tags of each seed.</summary>
    public IReadOnlyList<IReadOnlyList<int>> SeedTags { get; init; } = [];

    /// <summary>Gets the traits of each seed.</summary>
    public IReadOnlyList<GameTraits> SeedTraits { get; init; } = [];

    /// <summary>Gets the descriptors the user wants more of.</summary>
    public IReadOnlyList<int> Favored { get; init; } = [];

    /// <summary>Gets the games the suggestions are to be less like.</summary>
    public IReadOnlyList<RejectedGame> Rejected { get; init; } = [];

    /// <summary>Gets what the group's suggestions are filtered by.</summary>
    public GameFilter Filter { get; init; } = new();
}
