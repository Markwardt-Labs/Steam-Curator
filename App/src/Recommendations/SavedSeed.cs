namespace Markwardt.SteamCurator;

/// <summary>A seed the user saved under a name.</summary>
internal sealed record SavedSeed
{
    /// <summary>Gets the name.</summary>
    public required string Name { get; init; }

    /// <summary>Gets what it runs recommendations with.</summary>
    public required SeedSetup Setup { get; init; }
}
