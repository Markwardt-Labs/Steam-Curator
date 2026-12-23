namespace Markwardt.SteamCurator;

/// <summary>One of the user's games, as the AI is told of it when it changes the tree.</summary>
internal sealed record EvidenceGame
{
    /// <summary>Gets the game.</summary>
    public required uint AppId { get; init; }

    /// <summary>Gets its name.</summary>
    public required string Name { get; init; }

    /// <summary>Gets what the user said of it.</summary>
    public required string Verdict { get; init; }

    /// <summary>Gets whether the user wants it, or null where what they said does not tell.</summary>
    public bool? IsWanted { get; init; }

    /// <summary>Gets how firmly the user said so, the more the higher.</summary>
    public int Strength { get; init; } = 1;

    /// <summary>Gets the names of its store tags, the foremost first.</summary>
    public IReadOnlyList<string> Tags { get; init; } = [];

    /// <summary>Gets what it was found to contain when it was read for this change, which is empty if it was not.</summary>
    public IReadOnlyList<string> Contents { get; init; } = [];
}
