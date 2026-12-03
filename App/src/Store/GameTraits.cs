namespace Markwardt.SteamCurator;

/// <summary>What the store says about how a game is played and whom it is for.</summary>
[Flags]
internal enum GameTraits
{
    /// <summary>None of the others, or nothing known.</summary>
    None = 0,

    /// <summary>Can be played alone.</summary>
    SinglePlayer = 1,

    /// <summary>Can be played with or against others.</summary>
    Multiplayer = 2,

    /// <summary>Can be played together with others as a team.</summary>
    CoOp = 4,

    /// <summary>Has sexual content that Steam marks as for adults only.</summary>
    AdultOnly = 8
}
