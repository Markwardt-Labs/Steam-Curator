namespace Markwardt.SteamCurator;

/// <summary>What the user thinks of a game. A higher value is a higher opinion.</summary>
internal enum Appraisal
{
    /// <summary>Hated.</summary>
    Hate = 1,

    /// <summary>Disliked.</summary>
    Dislike = 2,

    /// <summary>Liked.</summary>
    Like = 3,

    /// <summary>Loved.</summary>
    Love = 4,

    /// <summary>Among the very best.</summary>
    Favorite = 5
}
