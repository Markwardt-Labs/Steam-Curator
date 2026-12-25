namespace Markwardt.SteamCurator;

/// <summary>What listed games are ordered by.</summary>
internal enum GameSort
{
    /// <summary>Nothing chosen: the filters decide the order.</summary>
    Default,

    /// <summary>Highest appraisal first, unappraised games last.</summary>
    Appraisal,

    /// <summary>Highest rating first, unreviewed games last.</summary>
    Rating,

    /// <summary>Most recently played first, never played games last.</summary>
    LastPlayed,

    /// <summary>Newest first, or soonest first for unreleased games. Games without a date are last.</summary>
    ReleaseDate,

    /// <summary>By name.</summary>
    Alphabetical,

    /// <summary>Highest tracking level first, untracked games last.</summary>
    Tracking,

    /// <summary>Most played first, unplayed games last.</summary>
    Playtime,

    /// <summary>Biggest installed game first, games that are not installed last.</summary>
    Size,

    /// <summary>In an order that is chosen by chance when this sort is chosen and kept until it is chosen again.</summary>
    Random,

    /// <summary>Biggest discount first, games not on sale last.</summary>
    Discount,

    /// <summary>Cheapest first, free games leading, games without a price to show last.</summary>
    Price
}
