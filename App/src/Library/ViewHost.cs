namespace Markwardt.SteamCurator;

/// <summary>What views need from the library whose choices they keep.</summary>
internal interface IViewHost : IFilterChoices
{
    /// <summary>Gets or sets whether cards give details, rather than being posters.</summary>
    bool IsDetailed { get; set; }

    /// <summary>Gets whether anything a view keeps has been chosen: a filter, an order or posters.</summary>
    bool HasViewChoices { get; }

    /// <summary>
    /// Chooses a set in place of what was chosen, leaving the shown games alone if nothing about which they are or their
    /// order changes.
    /// </summary>
    /// <param name="filters">The set.</param>
    void FilterBy(FilterSet filters);
}
