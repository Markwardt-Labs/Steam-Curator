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

    /// <summary>Gets the store's wording of the verdict, only on a first page of every kind of review.</summary>
    public string? ScoreLabel { get; init; }

    /// <summary>Gets the number of matching reviews that recommend the game, counted where <see cref="ScoreLabel"/> is.</summary>
    public int Positive { get; init; }

    /// <summary>Gets the number of matching reviews that do not, counted where <see cref="ScoreLabel"/> is.</summary>
    public int Negative { get; init; }
}
