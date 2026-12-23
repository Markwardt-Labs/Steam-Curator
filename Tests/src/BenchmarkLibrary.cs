namespace Markwardt.SteamCurator.Tests;

/// <summary>What the benchmarks take from a copy of a real account's database, which is all that is ever written to.</summary>
/// <param name="storage">Where the copy is put.</param>
internal sealed class BenchmarkLibrary(TestStorage storage)
{
    private readonly Dictionary<uint, IGameEntry> entries = [];
    private readonly HashSet<uint> ignored = [];

    /// <summary>Gets the account.</summary>
    public string Account { get; private set; } = string.Empty;

    /// <summary>Gets the copied databases.</summary>
    public AccountDatabases Databases { get; private set; } = null!;

    /// <summary>Gets the appraisals.</summary>
    public Dictionary<uint, Appraisal> Appraisals { get; } = [];

    /// <summary>Gets the dismissed games.</summary>
    public IReadOnlyDictionary<uint, Dismissal> Dismissals { get; private set; } = new Dictionary<uint, Dismissal>();

    /// <summary>Gets the tracked games.</summary>
    public IReadOnlyDictionary<uint, Tracking> Tracking { get; private set; } = new Dictionary<uint, Tracking>();

    /// <summary>Gets the ignored games.</summary>
    public IReadOnlySet<uint> Ignored => ignored;

    /// <summary>Gets the descriptor tree, descriptions and notes.</summary>
    public DescriptorState State { get; private set; } = new();

    /// <summary>Gets the store information at hand.</summary>
    public Dictionary<uint, StoreGame> Info { get; } = [];

    /// <summary>Gets the names of the store tags.</summary>
    public Dictionary<int, string> TagNames { get; private set; } = [];

    /// <summary>Copies the largest account database of the app's data folder and reads it.</summary>
    /// <param name="data">The app's data folder.</param>
    /// <param name="store">Reads the information of appraised games that none is kept of.</param>
    /// <param name="cancellation">Abandons the work.</param>
    /// <returns>A task.</returns>
    public async Task Load(string data, ISteamStore store, CancellationToken cancellation = default)
    {
        string source = Directory.GetFiles(Path.Combine(data, "accounts"), "account-*.db").OrderByDescending(x => new FileInfo(x).Length).First();
        Account = Path.GetFileNameWithoutExtension(source)["account-".Length..];
        Directory.CreateDirectory(storage.PathOf("accounts"));
        foreach (string file in new[] { source, $"{source}-wal" }.Where(File.Exists))
        {
            File.Copy(file, storage.PathOf($"accounts/{Path.GetFileName(file)}"));
        }

        Databases = storage.Databases();
        Databases.Use(Account);
        EarlierFiles files = storage.Earlier();
        foreach ((uint appId, Appraisal appraisal) in await new AppraisalStore(Databases, files).Load(Account, cancellation))
        {
            Appraisals[appId] = appraisal;
        }

        Dismissals = await new DismissalStore(Databases).Load(Account, cancellation);
        Tracking = await new TrackedStore(Databases).Load(Account, cancellation);
        State = await new DescriptorStore(Databases).Load(Account, cancellation);
        LibrarySnapshot snapshot = await new LibraryCache(Databases, files).Load(Account, cancellation)
            ?? throw new InvalidOperationException("Nothing is saved of the account's lists.");
        TagNames = snapshot.Tags.ToDictionary(x => x.Id, x => x.Name);
        ignored.UnionWith(snapshot.Lists?.Ignored ?? []);
        foreach (StoreGame game in snapshot.Info)
        {
            Info[game.AppId] = game;
        }

        uint[] missing = Appraisals.Keys.Concat(Dismissals.Keys).Where(x => !Info.ContainsKey(x)).Distinct().ToArray();
        if (missing.Length > 0)
        {
            foreach (StoreGame game in await store.GetGames(missing, "US", cancellation))
            {
                Info[game.AppId] = game;
            }
        }
    }

    /// <summary>Gets the one entry standing for a game, marked as the library has it.</summary>
    /// <param name="appId">The game.</param>
    /// <returns>The entry.</returns>
    public IGameEntry Entry(uint appId)
    {
        if (!entries.TryGetValue(appId, out IGameEntry? entry))
        {
            entry = new GameEntry(appId, Mock.Of<IGameActions>()) { Info = Info.GetValueOrDefault(appId) };
            entry.Appraisal = Appraisals.TryGetValue(appId, out Appraisal appraisal) ? appraisal : null;
            entry.SavedTracking = Tracking.TryGetValue(appId, out Tracking level) ? level : null;
            entry.IsDismissalSaved = Dismissals.ContainsKey(appId);
            entry.IsExpelledSaved = Dismissals.TryGetValue(appId, out Dismissal dismissal) && dismissal == Dismissal.Expelled;
            entry.IsIgnored = ignored.Contains(appId);
            entries.Add(appId, entry);
        }

        return entry;
    }
}
