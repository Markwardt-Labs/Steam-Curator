namespace Markwardt.SteamCurator;

/// <summary>What the recommendation screen needs from the library it is part of.</summary>
internal interface IRecommendationHost
{
    /// <summary>Gets whether the account's games are loaded far enough to search.</summary>
    bool CanRecommend { get; }

    /// <summary>Gets the country the store is viewed from.</summary>
    string Country { get; }

    /// <summary>Gets every appraised game, with its store information where the store has any.</summary>
    /// <param name="cancellation">Abandons the read.</param>
    /// <returns>The games.</returns>
    /// <exception cref="SteamStoreException">Missing information could not be read.</exception>
    Task<IReadOnlyList<IGameEntry>> GetAppraised(CancellationToken cancellation = default);

    /// <summary>Gets the games avoided or expelled without an appraisal that the store's information is known of. Passed games say nothing of the user's taste, so are not among them.</summary>
    /// <returns>The games.</returns>
    IReadOnlyList<IGameEntry> GetDismissed();

    /// <summary>Gets the games tracked, or on the wishlist, without an appraisal that the store's information is known of.</summary>
    /// <returns>The games.</returns>
    IReadOnlyList<IGameEntry> GetTracked();

    /// <summary>Tells whether a game must not be suggested, having been appraised, ignored, dismissed or tracked.</summary>
    /// <param name="appId">The game.</param>
    /// <returns>Whether to leave it out.</returns>
    bool IsExcluded(uint appId);

    /// <summary>Finds the games the app knows the name of, among which the user picks seeds.</summary>
    /// <param name="term">Text a name contains, in any case.</param>
    /// <param name="limit">The most games to give.</param>
    /// <returns>The games, those whose name begins with the text first and otherwise by name.</returns>
    IReadOnlyList<IGameEntry> FindGames(string term, int limit);

    /// <summary>Gets the one entry standing for a game.</summary>
    /// <param name="appId">The game.</param>
    /// <returns>The entry.</returns>
    IGameEntry Entry(uint appId);
}

/// <summary>Extensions of <see cref="IRecommendationHost"/>.</summary>
internal static class RecommendationHostExtensions
{
    extension(IRecommendationHost host)
    {
        /// <summary>Finds games as <see cref="IRecommendationHost.FindGames"/> does, as a seed keeps them.</summary>
        /// <param name="term">Text a name contains, in any case.</param>
        /// <param name="limit">The most games to give.</param>
        /// <returns>The games.</returns>
        public IReadOnlyList<NamedGame> FindNamed(string term, int limit)
            => host.FindGames(term, limit).Select(x => new NamedGame { AppId = x.AppId, Name = x.Name }).ToList();
    }
}
