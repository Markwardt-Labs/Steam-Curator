namespace Markwardt.SteamCurator;

/// <summary>The lists of games that can be browsed.</summary>
internal enum GameList
{
    /// <summary>The games that pass the filters: from the account's own where they ask for that, and else from the whole store.</summary>
    All,

    /// <summary>The ignored games, by name.</summary>
    Ignored,

    /// <summary>Suggestions drawn from the user's appraisals.</summary>
    Recommended
}
