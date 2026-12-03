namespace Markwardt.SteamCurator;

/// <summary>An account's views.</summary>
internal sealed record SavedViews
{
    /// <summary>Gets what the Default view, which every account has, filters by.</summary>
    public FilterSet Default { get; init; } = new();

    /// <summary>Gets the views the user made.</summary>
    public IReadOnlyList<SavedView> Named { get; init; } = [];
}
