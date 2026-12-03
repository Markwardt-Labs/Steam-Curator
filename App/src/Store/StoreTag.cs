namespace Markwardt.SteamCurator;

/// <summary>A tag that games are labelled with on the Steam store.</summary>
internal sealed record StoreTag
{
    /// <summary>Gets the tag's id.</summary>
    public required int Id { get; init; }

    /// <summary>Gets the tag's name.</summary>
    public required string Name { get; init; }
}
