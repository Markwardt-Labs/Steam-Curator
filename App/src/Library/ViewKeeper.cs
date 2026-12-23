namespace Markwardt.SteamCurator;

/// <summary>Keeps views: sets of the filters of the games list.</summary>
/// <param name="host">The library whose filters they are.</param>
/// <param name="store">Saves them.</param>
internal sealed class ViewKeeper(IViewHost host, IViewStore store) : ISettingsKeeper<FilterSet>
{
    /// <inheritdoc />
    public string Noun => "view";

    /// <inheritdoc />
    public string Contents => "filters";

    /// <inheritdoc />
    public bool IsDefaultFixed => false;

    /// <inheritdoc />
    public FilterSet Initial { get; } = new();

    /// <inheritdoc />
    public bool HasChoices => host.HasViewChoices;

    /// <inheritdoc />
    public async Task<SettingsCollection<FilterSet>> Load(string account, CancellationToken cancellation = default)
    {
        SavedViews read = await store.Load(account, cancellation);
        return new() { Default = read.Default, Start = read.Start, Named = read.Named.Select(x => (x.Name, x.Filters)).ToList() };
    }

    /// <inheritdoc />
    public Task Save(string account, SettingsCollection<FilterSet> settings, CancellationToken cancellation = default)
        => store.Save(
            account,
            new() { Default = settings.Default, Start = settings.Start, Named = settings.Named.Select(x => new SavedView { Name = x.Name, Filters = x.Settings }).ToList() },
            cancellation);

    /// <inheritdoc />
    public FilterSet Capture()
        => FilterSet.From(host);

    /// <inheritdoc />
    public void Apply(FilterSet settings)
        => host.FilterBy(settings);

    /// <inheritdoc />
    public bool IsKept(FilterSet settings)
        => settings.IsKeptBy(host);
}
