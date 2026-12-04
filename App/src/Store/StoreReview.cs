namespace Markwardt.SteamCurator;

/// <summary>One user's review of a game. The store does not say what the user is called.</summary>
internal sealed record StoreReview
{
    /// <summary>Gets the user's Steam ID.</summary>
    public required string SteamId { get; init; }

    /// <summary>Gets what was written, with the store's formatting tags.</summary>
    public required string Text { get; init; }

    /// <summary>Gets the store's name for the language it is written in.</summary>
    public required string Language { get; init; }

    /// <summary>Gets whether the user recommends the game.</summary>
    public required bool IsPositive { get; init; }

    /// <summary>Gets when it was written.</summary>
    public required DateTimeOffset Created { get; init; }

    /// <summary>Gets when it was last edited, which is when it was written if never.</summary>
    public required DateTimeOffset Updated { get; init; }

    /// <summary>Gets how many users found it helpful.</summary>
    public int HelpfulVotes { get; init; }

    /// <summary>Gets how many users found it funny.</summary>
    public int FunnyVotes { get; init; }

    /// <summary>Gets the number of comments on it.</summary>
    public int Comments { get; init; }

    /// <summary>Gets how many reviews the user has written.</summary>
    public int ReviewerReviews { get; init; }

    /// <summary>Gets how long the user has played, in minutes.</summary>
    public int PlayedMinutes { get; init; }

    /// <summary>Gets how long the user had played when writing, in minutes, or null if unknown.</summary>
    public int? PlayedMinutesAtReview { get; init; }

    /// <summary>Gets whether the user bought the game on Steam.</summary>
    public bool IsSteamPurchase { get; init; }

    /// <summary>Gets whether the user says they got the game for free.</summary>
    public bool IsReceivedForFree { get; init; }

    /// <summary>Gets whether it was written while the game was in early access.</summary>
    public bool IsEarlyAccess { get; init; }

    /// <summary>Gets whether the user has since had the money back.</summary>
    public bool IsRefunded { get; init; }

    /// <summary>Gets whether the user played mostly on a Steam Deck.</summary>
    public bool IsSteamDeck { get; init; }

    /// <summary>Gets the developer's answer, with the store's formatting tags, or null for none.</summary>
    public string? Response { get; init; }

    /// <summary>Gets when the developer answered.</summary>
    public DateTimeOffset? Responded { get; init; }
}
