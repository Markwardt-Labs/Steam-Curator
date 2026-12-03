namespace Markwardt.SteamCurator.Tests;

/// <summary>The ownership filters that suggestions are tried with.</summary>
public enum GameOwnershipChoice
{
    /// <summary>Nothing chosen.</summary>
    None,

    /// <summary>Shared games only.</summary>
    IncludeShared,

    /// <summary>Wishlisted games only.</summary>
    IncludeWishlisted,

    /// <summary>Neither shared nor wishlisted games.</summary>
    ExcludeSharedAndWishlisted
}
