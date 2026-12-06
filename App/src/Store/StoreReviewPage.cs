namespace Markwardt.SteamCurator;

/// <summary>Part of a game's reviews.</summary>
internal sealed record StoreReviewPage
{
    /// <summary>Gets the reviews, in the order asked for.</summary>
    public required IReadOnlyList<StoreReview> Reviews { get; init; }

    /// <summary>Gets where the next page goes on from, or null if the store gave no such place.</summary>
    public string? Cursor { get; init; }

    /// <summary>Gets the number of reviews that match, on all pages together.</summary>
    public int Total { get; init; }
}
