namespace Markwardt.SteamCurator;

/// <summary>How soon a game waiting to be described is wanted, the soonest first.</summary>
internal enum QueuePriority
{
    /// <summary>Suggested in the recommendations now shown, or a seed of them.</summary>
    Results,

    /// <summary>Opened by the user.</summary>
    Opened,

    /// <summary>Owned, wishlisted, tracked or appraised.</summary>
    Library,

    /// <summary>Only seen.</summary>
    Seen
}
