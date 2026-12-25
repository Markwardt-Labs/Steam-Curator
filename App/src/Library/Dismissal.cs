namespace Markwardt.SteamCurator;

/// <summary>How the user has dismissed a game. No level is suggested again, and they differ in what it says of the user's taste.</summary>
internal enum Dismissal
{
    /// <summary>Not to be suggested, which says nothing against games like it.</summary>
    Passed = 1,

    /// <summary>No interest, which counts a little against games like it.</summary>
    Avoided = 2,

    /// <summary>A strong disinterest, which counts more against games like it than avoiding does.</summary>
    Expelled = 3
}
