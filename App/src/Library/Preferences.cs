namespace Markwardt.SteamCurator;

/// <summary>What an account's user has chosen about how the app behaves, apart from what filters the games.</summary>
internal sealed record Preferences
{
    /// <summary>Gets whether a game's information screen opens on its details tab rather than its overview.</summary>
    public bool OpensOnDetails { get; init; }
}
