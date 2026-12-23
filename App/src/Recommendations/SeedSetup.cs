namespace Markwardt.SteamCurator;

/// <summary>How recommendations are run: the seed groups, what filters them all and what is never drawn.</summary>
internal sealed record SeedSetup
{
    /// <summary>Gets the groups, each of which finds suggestions of its own. By default three, with nothing added.</summary>
    public IReadOnlyList<SeedGroupSetup> Groups { get; init; } = [new(), new(), new()];

    /// <summary>Gets the filters that apply to every group.</summary>
    public SeedFilters Filters { get; init; } = new();

    /// <summary>Gets the games that are never drawn from.</summary>
    public IReadOnlyList<NamedGame> Removed { get; init; } = [];

    /// <summary>Gets whether nothing is missing, as something could be of saved data that is damaged.</summary>
    public bool IsWhole => Groups is { Count: > 0 } && Groups.All(x => x is { IsWhole: true }) && Filters is { IsWhole: true }
        && Removed is not null && Removed.All(x => x is { Name: not null });

    /// <summary>Tells whether this runs recommendations as another does, whatever order things were chosen in.</summary>
    /// <param name="other">The other.</param>
    /// <returns>Whether they are alike.</returns>
    public bool Matches(SeedSetup other)
        => Signature() == other.Signature();

    private string Signature()
    {
        List<NamedGame> Sorted(IReadOnlyList<NamedGame> games)
            => games.Select(x => x with { Name = string.Empty }).OrderBy(x => x.AppId).ToList();

        return JsonSerializer.Serialize(this with
        {
            Groups = Groups.Select(x => x with
            {
                Added = Sorted(x.Added),
                Favored = x.Favored.Select(y => y with { Name = string.Empty }).OrderBy(y => y.Id).ToList(),
                Rejected = Sorted(x.Rejected),
                Filters = x.Filters.Normalize()
            }).ToList(),
            Filters = Filters.Normalize(),
            Removed = Sorted(Removed)
        });
    }
}
