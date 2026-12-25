namespace Markwardt.SteamCurator;

/// <summary>Which games a search of the store lists first.</summary>
internal enum StoreSearchOrder
{
    /// <summary>Released and unreleased games, highest rated first.</summary>
    Rating,

    /// <summary>Released games only, newest first.</summary>
    Newest,

    /// <summary>Unreleased games only, the soonest first.</summary>
    Upcoming,

    /// <summary>Released and unreleased games, by name.</summary>
    Name,

    /// <summary>Released and unreleased games, cheapest first: free ones, then by price, then those without one.</summary>
    Price
}
