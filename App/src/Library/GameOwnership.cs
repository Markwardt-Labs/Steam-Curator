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

    /// <summary>On the wishlist.</summary>
    Wishlisted = 4,

    /// <summary>Ignored on Steam without an appraisal, which is how the user says it holds no interest.</summary>
    Dismissed = 8
}
