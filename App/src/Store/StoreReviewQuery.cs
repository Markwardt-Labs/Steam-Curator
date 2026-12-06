namespace Markwardt.SteamCurator;

/// <summary>Which of a game's English reviews to read, the most helpful first.</summary>
internal sealed record StoreReviewQuery
{
    /// <summary>Gets the game.</summary>
    public required uint AppId { get; init; }

    /// <summary>Gets which verdict is read.</summary>
    public required ReviewKind Kind { get; init; }

    /// <summary>Gets where to go on from, as the page before gave it, or null for the first page.</summary>
    public string? Cursor { get; init; }

    /// <summary>Gets the most reviews to read, no more than 100.</summary>
    public required int Count { get; init; }
}
