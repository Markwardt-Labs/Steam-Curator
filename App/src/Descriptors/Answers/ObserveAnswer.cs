namespace Markwardt.SteamCurator;

/// <summary>The AI's answer to being asked what games contain.</summary>
internal sealed record ObserveAnswer
{
    /// <summary>Gets the games.</summary>
    public required ObservedGame[] Games { get; init; }
}
