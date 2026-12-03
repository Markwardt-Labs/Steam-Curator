namespace Markwardt.SteamCurator;

/// <summary>The lists of games that can be browsed.</summary>
internal enum GameList
{
    /// <summary>The games the account owns, most recently played first.</summary>
    Owned,

    /// <summary>The wishlisted games, highest rated first.</summary>
    Wishlist,

    /// <summary>Every game on the store that is not ignored, highest rated first.</summary>
    All,

    /// <summary>The ignored games, by name.</summary>
    Ignored,

    /// <summary>Suggestions drawn from the user's appraisals.</summary>
    Recommended
}
