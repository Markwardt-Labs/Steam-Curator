namespace Markwardt.SteamCurator;

/// <summary>What a search for recommendations found.</summary>
internal sealed record RecommendationResult
{
    /// <summary>Gets what each seed group found, in the order of the groups.</summary>
    public required IReadOnlyList<GroupResult> Groups { get; init; }

    /// <summary>Gets what went wrong for some of the games drawn from, or null if nothing did.</summary>
    public string? Problem { get; init; }

    /// <summary>Gets what the user appraised games.</summary>
    public IReadOnlyDictionary<uint, Appraisal> Appraisals { get; init; } = new Dictionary<uint, Appraisal>();

    /// <summary>Gets the games drawn from, by any group.</summary>
    public IReadOnlyList<uint> Seeds => Groups.SelectMany(x => x.Seeds).Distinct().ToList();
}
