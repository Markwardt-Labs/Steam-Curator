namespace Markwardt.SteamCurator;

/// <summary>What the recommendation screen needs from the library it is part of.</summary>
internal interface IRecommendationHost
{
    /// <summary>Gets whether the account's games are loaded far enough to search.</summary>
    bool CanRecommend { get; }

    /// <summary>Gets the tag filter.</summary>
    ITagFilter Tags { get; }

    /// <summary>Gets the trait filter.</summary>
    ITraitFilter Traits { get; }

    /// <summary>Gets the text that game names must contain.</summary>
    string NameFilter { get; }

    /// <summary>Gets the country the store is viewed from.</summary>
    string Country { get; }

    /// <summary>Gets every appraised game, with its store information where the store has any.</summary>
    /// <param name="cancellation">Abandons the read.</param>
    /// <returns>The games.</returns>
    /// <exception cref="SteamStoreException">Missing information could not be read.</exception>
    Task<IReadOnlyList<IGameEntry>> GetAppraised(CancellationToken cancellation = default);

    /// <summary>Tells whether a game must not be suggested, having been appraised or ignored.</summary>
    /// <param name="appId">The game.</param>
    /// <returns>Whether to leave it out.</returns>
    bool IsExcluded(uint appId);

    /// <summary>Gets the one entry standing for a game.</summary>
    /// <param name="appId">The game.</param>
    /// <returns>The entry.</returns>
    IGameEntry Entry(uint appId);
}
