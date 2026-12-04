namespace Markwardt.SteamCurator;

/// <summary>Which reviews are read by how the reviewer came by the game.</summary>
internal enum ReviewPurchase
{
    /// <summary>Those who bought it on Steam, whom the store's score counts.</summary>
    Steam,

    /// <summary>Everyone.</summary>
    All,

    /// <summary>Those who came by it elsewhere, such as with a key.</summary>
    Other
}
