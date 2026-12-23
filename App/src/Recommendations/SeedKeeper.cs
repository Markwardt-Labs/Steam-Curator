namespace Markwardt.SteamCurator;

/// <summary>Keeps seeds: the ways the user runs recommendations.</summary>
/// <param name="seeds">The seed as the user edits it.</param>
/// <param name="store">Saves them.</param>
internal sealed class SeedKeeper(IRecommendationSeeds seeds, ISeedStore store) : ISettingsKeeper<SeedSetup>
{
    /// <inheritdoc />
    public string Noun => "seed";

    /// <inheritdoc />
    public string Contents => "groups and filters";

    /// <inheritdoc />
    public bool IsDefaultFixed => true;

    /// <inheritdoc />
    public SeedSetup Initial { get; } = new();

    /// <inheritdoc />
    public bool HasChoices => !seeds.Capture().Matches(Initial);

    /// <inheritdoc />
    public async Task<SettingsCollection<SeedSetup>> Load(string account, CancellationToken cancellation = default)
    {
        SavedSeeds read = await store.Load(account, cancellation);
        return new() { Default = Initial, Start = read.Start, Named = read.Named.Select(x => (x.Name, x.Setup)).ToList() };
    }

    /// <inheritdoc />
    public Task Save(string account, SettingsCollection<SeedSetup> settings, CancellationToken cancellation = default)
        => store.Save(
            account,
            new() { Start = settings.Start, Named = settings.Named.Select(x => new SavedSeed { Name = x.Name, Setup = x.Settings }).ToList() },
            cancellation);

    /// <inheritdoc />
    public SeedSetup Capture()
        => seeds.Capture();

    /// <inheritdoc />
    public void Apply(SeedSetup settings)
        => seeds.Apply(settings);

    /// <inheritdoc />
    public bool IsKept(SeedSetup settings)
        => seeds.Capture().Matches(settings);
}
