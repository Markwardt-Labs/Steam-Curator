namespace Markwardt.SteamCurator;

/// <summary>What the AI said of one game.</summary>
internal sealed record DescribedGame
{
    /// <summary>Gets the game's place among those asked about.</summary>
    public required int Key { get; init; }

    /// <summary>Gets whether it would not describe the game.</summary>
    public bool Declined { get; init; }

    /// <summary>Gets the descriptors the game is built around.</summary>
    public int[]? Core { get; init; }

    /// <summary>Gets the descriptors that are a significant part of it.</summary>
    public int[]? Prominent { get; init; }

    /// <summary>Gets the descriptors it has in passing.</summary>
    public int[]? Incidental { get; init; }

    /// <summary>Gets the judgments nothing read bears on.</summary>
    public int[]? Unknown { get; init; }
}
