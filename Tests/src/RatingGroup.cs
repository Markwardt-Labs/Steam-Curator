namespace Markwardt.SteamCurator.Tests;

/// <summary>A seed group's suggestions to be marked.</summary>
internal sealed record RatingGroup
{
    /// <summary>Gets what the group is called.</summary>
    public required string Name { get; init; }

    /// <summary>Gets the names of the games added to it.</summary>
    public required IReadOnlyList<string> Added { get; init; }

    /// <summary>Gets the suggestions, in the order they are shown.</summary>
    public required IReadOnlyList<StoreGameDetails> Games { get; init; }
}
