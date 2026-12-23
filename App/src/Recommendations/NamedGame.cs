namespace Markwardt.SteamCurator;

/// <summary>A game the user picked for a seed, with the name it is listed by.</summary>
internal sealed record NamedGame
{
    /// <summary>Gets the Steam application id.</summary>
    public required uint AppId { get; init; }

    /// <summary>Gets the game's name.</summary>
    public required string Name { get; init; }
}
