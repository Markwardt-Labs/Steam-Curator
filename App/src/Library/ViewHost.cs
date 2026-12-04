namespace Markwardt.SteamCurator;

/// <summary>What views need from the library whose filters they keep.</summary>
internal interface IViewHost : IFilterChoices
{
    /// <summary>Gets whether anything a view keeps is filtered or ordered by.</summary>
    bool HasViewFilters { get; }

    /// <summary>Filters by a set in place of what was chosen, leaving the shown games alone if that changes nothing.</summary>
    /// <param name="filters">The set.</param>
    void FilterBy(FilterSet filters);
}
