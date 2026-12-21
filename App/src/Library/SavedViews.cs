namespace Markwardt.SteamCurator;

/// <summary>An account's views.</summary>
internal sealed record SavedViews
{
    /// <summary>Gets what the Default view, which every account has, filters by.</summary>
    public FilterSet Default { get; init; } = new();

    /// <summary>Gets the name of the view that is selected when the app starts, or null for the Default view.</summary>
    public string? Start { get; init; }

    /// <summary>Gets the views the user made.</summary>
    public IReadOnlyList<SavedView> Named { get; init; } = [];

    /// <summary>Gets whether nothing is missing, as JSON can put a null wherever the types say there is none.</summary>
    public bool IsWhole => Default is { IsWhole: true } && Named is not null && Named.All(x => x is { Name: not null, Filters.IsWhole: true });
}
