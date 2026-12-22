namespace Markwardt.SteamCurator;

/// <summary>What the AI found a game to be like.</summary>
internal sealed record GameReading
{
    /// <summary>Gets the game.</summary>
    public required uint AppId { get; init; }

    /// <summary>Gets whether the AI would not describe the game.</summary>
    public bool IsDeclined { get; init; }

    /// <summary>Gets what was found of each descriptor asked about.</summary>
    public IReadOnlyDictionary<int, DescriptorLevel> Levels { get; init; } = new Dictionary<int, DescriptorLevel>();
}
