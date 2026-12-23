namespace Markwardt.SteamCurator.Tests;

/// <summary>A group with one of its games hidden from it, and from all that is known of the user.</summary>
internal sealed record SeedTrial
{
    /// <summary>Gets how its group was made.</summary>
    public required string Kind { get; init; }

    /// <summary>Gets which group of all it is of.</summary>
    public required int Group { get; init; }

    /// <summary>Gets the games added to the seed group.</summary>
    public required IReadOnlyList<uint> Added { get; init; }

    /// <summary>Gets the game of the group that is to be found.</summary>
    public required uint Target { get; init; }

    /// <summary>Gets every game nothing is told of: the target, and others of the user's to tell the order by.</summary>
    public required IReadOnlySet<uint> Hidden { get; init; }
}
