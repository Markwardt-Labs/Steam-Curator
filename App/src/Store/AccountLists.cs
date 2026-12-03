namespace Markwardt.SteamCurator;

/// <summary>The lists an account keeps on the store.</summary>
internal sealed record AccountLists
{
    /// <summary>Gets the wishlisted games.</summary>
    public required IReadOnlyList<uint> Wishlist { get; init; }

    /// <summary>Gets the ignored games.</summary>
    public required IReadOnlyList<uint> Ignored { get; init; }
}
