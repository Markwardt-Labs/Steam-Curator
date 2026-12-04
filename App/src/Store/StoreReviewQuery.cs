namespace Markwardt.SteamCurator;

/// <summary>Which of a game's reviews to read.</summary>
internal sealed record StoreReviewQuery
{
    /// <summary>Gets the game.</summary>
    public required uint AppId { get; init; }

    /// <summary>Gets the order.</summary>
    public ReviewSort Sort { get; init; }

    /// <summary>Gets which verdicts are read.</summary>
    public ReviewKind Kind { get; init; }

    /// <summary>Gets which purchases are read.</summary>
    public ReviewPurchase Purchase { get; init; }

    /// <summary>Gets whether reviews in every language are read, rather than only English ones.</summary>
    public bool IsAllLanguages { get; init; }

    /// <summary>Gets the earliest time of writing, or null for any.</summary>
    public DateTimeOffset? Since { get; init; }

    /// <summary>Gets the fewest hours played when writing, or null for no limit.</summary>
    public int? MinimumHours { get; init; }

    /// <summary>Gets the most hours played when writing, or null for no limit.</summary>
    public int? MaximumHours { get; init; }

    /// <summary>Gets whether only reviewers who played mostly on a Steam Deck are read.</summary>
    public bool IsSteamDeckOnly { get; init; }

    /// <summary>Gets whether reviews from periods the store counts as off topic review bombing are read too.</summary>
    public bool IncludesOffTopic { get; init; }

    /// <summary>Gets where to go on from, as the page before gave it, or null for the first page.</summary>
    public string? Cursor { get; init; }

    /// <summary>Gets the most reviews to read, no more than 100.</summary>
    public required int Count { get; init; }
}
