namespace Markwardt.SteamCurator;

/// <summary>What a seed keeps of one of its groups.</summary>
internal sealed record SeedGroupSetup
{
    /// <summary>Gets the games that are always drawn from.</summary>
    public IReadOnlyList<NamedGame> Added { get; init; } = [];

    /// <summary>Gets how many games are drawn on top of the added ones.</summary>
    public int Draws { get; init; } = 5;

    /// <summary>Gets the descriptors the user wants more of.</summary>
    public IReadOnlyList<NamedDescriptor> Favored { get; init; } = [];

    /// <summary>Gets the games the suggestions are to be less like.</summary>
    public IReadOnlyList<NamedGame> Rejected { get; init; } = [];

    /// <summary>Gets the filters of the group alone.</summary>
    public SeedFilters Filters { get; init; } = new();

    /// <summary>Gets whether nothing is missing, as something could be of saved data that is damaged.</summary>
    public bool IsWhole => Added is not null && Added.All(x => x is { Name: not null })
        && Favored is not null && Favored.All(x => x is { Name: not null }) && Rejected is not null && Rejected.All(x => x is { Name: not null }) && Filters is { IsWhole: true };
}
