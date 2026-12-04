namespace Markwardt.SteamCurator;

/// <summary>What the recommendation screen needs from the library it is part of.</summary>
internal interface IRecommendationHost : IFilterChoices
{
    /// <summary>Gets whether the account's games are loaded far enough to search.</summary>
    bool CanRecommend { get; }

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

    /// <summary>Gets the ways a game belongs to the account.</summary>
    /// <param name="appId">The game.</param>
    /// <returns>The ways, none for a game that is not known to belong in any.</returns>
    GameOwnership OwnershipOf(uint appId);

    /// <summary>Gets the user's custom tags on a game.</summary>
    /// <param name="appId">The game.</param>
    /// <returns>The tags.</returns>
    IReadOnlyList<CustomTag> CustomTagsOf(uint appId);

    /// <summary>Gets the one entry standing for a game.</summary>
    /// <param name="appId">The game.</param>
    /// <returns>The entry.</returns>
    IGameEntry Entry(uint appId);
}
