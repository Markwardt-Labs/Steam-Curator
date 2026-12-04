namespace Markwardt.SteamCurator;

/// <summary>A tag the user made.</summary>
internal sealed record CustomTag
{
    /// <summary>Gets the number the tag is known by, which no other tag of the account has had.</summary>
    public required int Id { get; init; }

    /// <summary>Gets the name, which no other tag of the account has, however it is cased.</summary>
    public required string Name { get; init; }
}
