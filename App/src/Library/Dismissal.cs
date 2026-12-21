namespace Markwardt.SteamCurator;

/// <summary>How much the user has no interest in a game they have dismissed.</summary>
internal enum Dismissal
{
    /// <summary>No interest.</summary>
    Dismissed = 1,

    /// <summary>A strong disinterest, which says more about the user's taste than being dismissed does.</summary>
    Expelled = 2
}
