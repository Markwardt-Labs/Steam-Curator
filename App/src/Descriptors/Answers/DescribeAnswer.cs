namespace Markwardt.SteamCurator;

/// <summary>The AI's answer to being asked about games.</summary>
internal sealed record DescribeAnswer
{
    /// <summary>Gets the games.</summary>
    public required DescribedGame[] Games { get; init; }
}
