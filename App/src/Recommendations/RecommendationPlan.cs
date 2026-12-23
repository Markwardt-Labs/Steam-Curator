namespace Markwardt.SteamCurator;

/// <summary>What a search for recommendations is to be run with.</summary>
internal sealed record RecommendationPlan
{
    /// <summary>Gets the seed groups, each of which finds suggestions of its own.</summary>
    public required IReadOnlyList<GroupPlan> Groups { get; init; }

    /// <summary>Gets the games that are never drawn from.</summary>
    public IReadOnlySet<uint> Removed { get; init; } = new HashSet<uint>();
}
