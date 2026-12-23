namespace Markwardt.SteamCurator.Tests;

/// <summary>What the benchmarks of seed groups are told by the environment, and what they open by it.</summary>
internal sealed class BenchmarkSession
{
    /// <summary>Gets where what is read and described is kept for good.</summary>
    public string Folder => Setting("CACHE")
        ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".cache", "steamcurator-benchmark");

    /// <summary>Gets a setting.</summary>
    /// <param name="name">The end of its variable's name.</param>
    /// <returns>Its value, or null if it is not set.</returns>
    public string? Setting(string name)
        => Environment.GetEnvironmentVariable($"STEAMCURATOR_BENCHMARK_{name}");

    /// <summary>Gets a setting that is a number.</summary>
    /// <param name="name">The end of its variable's name.</param>
    /// <param name="fallback">The number when it is not set.</param>
    /// <returns>The number.</returns>
    public int Number(string name, int fallback)
        => int.TryParse(Setting(name), CultureInfo.InvariantCulture, out int value) ? value : fallback;

    /// <summary>Makes a client of the store, as the app's is.</summary>
    /// <returns>The client, which is the caller's to dispose of.</returns>
    public HttpClient Http()
    {
        HttpClient http = new(new RetryHandler(new SocketsHttpHandler(), 3, TimeSpan.FromSeconds(1))) { Timeout = TimeSpan.FromSeconds(30) };
        http.DefaultRequestHeaders.UserAgent.ParseAdd("SteamCurator");
        return http;
    }

    /// <summary>Copies and reads the account of the data folder in STEAMCURATOR_BENCHMARK, and opens the cache for its tree.</summary>
    /// <param name="store">Reads what the account keeps nothing of.</param>
    /// <param name="storage">Where the copy is put.</param>
    /// <param name="cancellation">Abandons the work.</param>
    /// <returns>The account, the cache and the store information of the games the account has described.</returns>
    public async Task<(BenchmarkLibrary Library, BenchmarkCache Cache, IReadOnlyList<StoreGame> Listings)> Open(
        ISteamStore store, TestStorage storage, CancellationToken cancellation = default)
    {
        string data = Environment.GetEnvironmentVariable("STEAMCURATOR_BENCHMARK")
            ?? throw new InvalidOperationException("Set STEAMCURATOR_BENCHMARK to the app's data folder.");
        BenchmarkLibrary library = new(storage);
        await library.Load(data, store, cancellation);
        BenchmarkCache cache = new(Folder);
        cache.Open(library.State.Tree);
        DescriptorStore kept = new(library.Databases);
        IReadOnlyDictionary<uint, GameDossier> dossiers = await kept.LoadDossiers(library.Account, library.State.Descriptions.Select(x => x.AppId).ToList(), cancellation);
        return (library, cache, dossiers.Values.Select(x => x.Game).ToList());
    }

    /// <summary>Makes a describer that spends the subscription of the signed in AI tool.</summary>
    /// <param name="library">The account.</param>
    /// <param name="cache">Keeps the descriptions.</param>
    /// <param name="store">Reads what games are described from.</param>
    /// <param name="storage">Where the AI's working files are put.</param>
    /// <param name="most">The most requests of the AI, unless STEAMCURATOR_BENCHMARK_REQUESTS says otherwise.</param>
    /// <returns>The describer.</returns>
    public BenchmarkDescriber Describer(BenchmarkLibrary library, BenchmarkCache cache, ISteamStore store, TestStorage storage, int most)
    {
        // As the app does, so that no tool bills a key in place of the subscription.
        foreach (string name in new[] { "ANTHROPIC_API_KEY", "ANTHROPIC_AUTH_TOKEN", "OPENAI_API_KEY", "CODEX_API_KEY" })
        {
            Environment.SetEnvironmentVariable(name, null);
        }

        string workspace = storage.PathOf("ai/workspace");
        Directory.CreateDirectory(workspace);
        DossierReader reader = new(store, new DescriptorStore(library.Databases), TimeProvider.System);
        DescriberAi ai = new(new Prompter(storage.PathOf("ai")), workspace);
        return new(library, cache, reader, ai, Number("REQUESTS", most));
    }
}
