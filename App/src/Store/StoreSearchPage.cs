namespace Markwardt.SteamCurator;

/// <summary>One page of a search of all games.</summary>
internal sealed record StoreSearchPage
{
    /// <summary>Gets the ids of the games on the page, highest rated first.</summary>
    public required IReadOnlyList<uint> AppIds { get; init; }

    /// <summary>Gets the number of games that match across all pages.</summary>
    public required int Total { get; init; }
}
