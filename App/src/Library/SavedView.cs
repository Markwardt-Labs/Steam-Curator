namespace Markwardt.SteamCurator;

/// <summary>A view the user made: filters kept under a name.</summary>
internal sealed record SavedView
{
    /// <summary>Gets the name, which no other view of the account has, however it is cased.</summary>
    public required string Name { get; init; }

    /// <summary>Gets what the view filters by.</summary>
    public required FilterSet Filters { get; init; }
}
