namespace Markwardt.SteamCurator;

/// <summary>The seeds an account saved. The Default seed is always the same, and so is not among them.</summary>
internal sealed record SavedSeeds
{
    /// <summary>Gets the name of the seed selected when the app starts, or null for the Default one.</summary>
    public string? Start { get; init; }

    /// <summary>Gets the saved seeds.</summary>
    public IReadOnlyList<SavedSeed> Named { get; init; } = [];

    /// <summary>Gets whether nothing is missing, as something could be of saved data that is damaged.</summary>
    public bool IsWhole => Named is not null && Named.All(x => x is { Name: not null, Setup.IsWhole: true });
}
