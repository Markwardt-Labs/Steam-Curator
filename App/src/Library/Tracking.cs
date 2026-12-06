namespace Markwardt.SteamCurator;

/// <summary>How much the user means to get to a game they track. A higher value is a higher priority.</summary>
internal enum Tracking
{
    /// <summary>Wanted, but not soon.</summary>
    Backburner = 1,

    /// <summary>Wanted, with no hurry either way.</summary>
    Tracked = 2,

    /// <summary>Wanted soon, ahead of the rest.</summary>
    Priority = 3
}
