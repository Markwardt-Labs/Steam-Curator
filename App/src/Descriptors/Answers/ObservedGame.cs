namespace Markwardt.SteamCurator;

/// <summary>What the AI said one game contains.</summary>
internal sealed record ObservedGame
{
    /// <summary>Gets the game's place among those asked about.</summary>
    public required int Key { get; init; }

    /// <summary>Gets the things it contains.</summary>
    public string[]? Contents { get; init; }
}
