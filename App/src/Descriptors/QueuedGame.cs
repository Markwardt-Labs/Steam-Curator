namespace Markwardt.SteamCurator;

/// <summary>A game waiting to be described.</summary>
internal sealed record QueuedGame
{
    /// <summary>Gets the game.</summary>
    public required uint AppId { get; init; }

    /// <summary>Gets how soon it is wanted.</summary>
    public required QueuePriority Priority { get; init; }

    /// <summary>Gets its place among those wanted as soon, the lower first.</summary>
    public required long Order { get; init; }
}
