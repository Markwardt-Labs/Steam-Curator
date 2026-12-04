namespace Markwardt.SteamCurator;

/// <summary>A search of the whole store.</summary>
internal sealed record StoreSearchQuery
{
    /// <summary>Gets the text games must match, or empty for any.</summary>
    public string Term { get; init; } = string.Empty;

    /// <summary>Gets the tags games must all have.</summary>
    public IReadOnlyList<int> IncludedTags { get; init; } = [];

    /// <summary>Gets the tags games must not have any of.</summary>
    public IReadOnlyList<int> ExcludedTags { get; init; } = [];

    /// <summary>Gets the traits games must all have.</summary>
    public GameTraits RequiredTraits { get; init; }

    /// <summary>
    /// Gets the highest price wanted, or null for any. The store only narrows by this for some countries and amounts, so
    /// the results can cost more.
    /// </summary>
    public decimal? MaximumPrice { get; init; }

    /// <summary>Gets which games come first.</summary>
    public StoreSearchOrder Order { get; init; }

    /// <summary>
    /// Gets whether only unreleased games are wanted, which <see cref="StoreSearchOrder.Upcoming"/> implies.
    /// </summary>
    public bool IsUpcomingOnly { get; init; }

    /// <summary>Gets the number of matches to skip, a multiple of <see cref="Count"/>.</summary>
    public int Start { get; init; }

    /// <summary>Gets the size of the page.</summary>
    public required int Count { get; init; }

    /// <summary>Gets the two letter country code the store is viewed from.</summary>
    public required string Country { get; init; }
}
