namespace Markwardt.SteamCurator;

/// <summary>An account's lists as last read, so that they can be shown before Steam has answered. It holds no secrets.</summary>
internal sealed record LibrarySnapshot
{
    /// <summary>Gets the account name.</summary>
    public required string Account { get; init; }

    /// <summary>Gets the two letter code of the country Steam saw the account in.</summary>
    public string Country { get; init; } = "US";

    /// <summary>Gets when all of it was last read from Steam without a failure, or null if that is not known.</summary>
    public DateTimeOffset? Refreshed { get; init; }

    /// <summary>Gets the owned and shared games.</summary>
    public IReadOnlyList<OwnedGame> Games { get; init; } = [];

    /// <summary>Gets the wishlisted and ignored games, or null if they have never been read.</summary>
    public AccountLists? Lists { get; init; }

    /// <summary>Gets the store's information about the games.</summary>
    public IReadOnlyList<StoreGame> Info { get; init; } = [];

    /// <summary>Gets the store's tags.</summary>
    public IReadOnlyList<StoreTag> Tags { get; init; } = [];
}
