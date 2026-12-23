namespace Markwardt.SteamCurator;

/// <summary>What the AI found a game to contain, in its own words rather than by any descriptor.</summary>
internal sealed record GameObservation
{
    /// <summary>Gets the game.</summary>
    public required uint AppId { get; init; }

    /// <summary>Gets the things it contains, one to a phrase.</summary>
    public required IReadOnlyList<string> Contents { get; init; }
}
