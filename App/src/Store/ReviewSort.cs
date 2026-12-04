namespace Markwardt.SteamCurator;

/// <summary>What reviews are ordered by, numbered as the store numbers them.</summary>
internal enum ReviewSort
{
    /// <summary>The reviews found most helpful first.</summary>
    Helpful,

    /// <summary>The newest first.</summary>
    Recent,

    /// <summary>The most lately edited first.</summary>
    Updated,

    /// <summary>The reviews found funniest first.</summary>
    Funny
}
