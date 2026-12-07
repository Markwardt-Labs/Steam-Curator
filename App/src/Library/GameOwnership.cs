namespace Markwardt.SteamCurator;

/// <summary>The ways a game can stand with the account.</summary>
[Flags]
internal enum GameOwnership
{
    /// <summary>None of the others, or nothing known.</summary>
    None = 0,

    /// <summary>In the library on a license of the account's own.</summary>
    Owned = 1,

    /// <summary>In the library only because it is shared with the account.</summary>
    Shared = 2,

    /// <summary>Tracked on the backburner, which is also what a game only on the wishlist is.</summary>
    Backburner = 4,

    /// <summary>Saved as dismissed, or ignored on Steam without an appraisal, which is how the user says it holds no interest.</summary>
    Dismissed = 8,

    /// <summary>Tracked as a priority.</summary>
    Priority = 16,

    /// <summary>Tracked between the backburner and a priority.</summary>
    Tracked = 32,

    /// <summary>Not released yet, according to the store.</summary>
    Unreleased = 64,

    /// <summary>Installed on this computer, according to Steam's files.</summary>
    Installed = 128
}
