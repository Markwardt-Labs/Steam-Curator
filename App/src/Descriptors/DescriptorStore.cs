namespace Markwardt.SteamCurator;

/// <summary>Keeps the descriptors, what games were found to be like and the games waiting, in an account's database.</summary>
internal interface IDescriptorStore
{
    /// <summary>Reads everything kept but the dossiers.</summary>
    /// <param name="account">The account name.</param>
    /// <param name="cancellation">Abandons the read.</param>
    /// <returns>What is kept.</returns>
    /// <exception cref="IOException">The database could not be used.</exception>
    /// <exception cref="UnauthorizedAccessException">Using the database is not permitted.</exception>
    /// <exception cref="InvalidDataException">What the user made is damaged, and was left as it is.</exception>
    Task<DescriptorState> Load(string account, CancellationToken cancellation = default);

    /// <summary>Keeps the tree and those it can be returned to.</summary>
    /// <param name="account">The account name.</param>
    /// <param name="tree">The tree.</param>
    /// <param name="history">The trees before it, the latest last.</param>
    /// <param name="cancellation">Abandons the write.</param>
    /// <returns>A task that completes when it is kept.</returns>
    Task SaveTree(string account, DescriptorTree tree, IReadOnlyList<DescriptorTree> history, CancellationToken cancellation = default);

    /// <summary>Keeps which descriptors the AI may not change.</summary>
    /// <param name="account">The account name.</param>
    /// <param name="locked">The descriptors.</param>
    /// <param name="cancellation">Abandons the write.</param>
    /// <returns>A task that completes when they are kept.</returns>
    Task SaveLocked(string account, IReadOnlyList<int> locked, CancellationToken cancellation = default);

    /// <summary>Keeps how much the user set by hand that they like descriptors.</summary>
    /// <param name="account">The account name.</param>
    /// <param name="scores">The scores by descriptor.</param>
    /// <param name="cancellation">Abandons the write.</param>
    /// <returns>A task that completes when they are kept.</returns>
    Task SaveSetScores(string account, IReadOnlyDictionary<int, int> scores, CancellationToken cancellation = default);

    /// <summary>Keeps how the user has set describing.</summary>
    /// <param name="account">The account name.</param>
    /// <param name="settings">The settings.</param>
    /// <param name="cancellation">Abandons the write.</param>
    /// <returns>A task that completes when they are kept.</returns>
    Task SaveSettings(string account, DescribingSettings settings, CancellationToken cancellation = default);

    /// <summary>Keeps what games were found to be like.</summary>
    /// <param name="account">The account name.</param>
    /// <param name="descriptions">The games, replacing what is kept of each.</param>
    /// <param name="cancellation">Abandons the write.</param>
    /// <returns>A task that completes when they are kept.</returns>
    Task SaveDescriptions(string account, IReadOnlyList<GameDescription> descriptions, CancellationToken cancellation = default);

    /// <summary>Keeps what the user wrote of a game, or forgets it if it is empty.</summary>
    /// <param name="account">The account name.</param>
    /// <param name="note">The note.</param>
    /// <param name="cancellation">Abandons the write.</param>
    /// <returns>A task that completes when it is kept.</returns>
    Task SaveNote(string account, GameNote note, CancellationToken cancellation = default);

    /// <summary>Adds games to those waiting, or changes how soon they are wanted.</summary>
    /// <param name="account">The account name.</param>
    /// <param name="games">The games.</param>
    /// <param name="cancellation">Abandons the write.</param>
    /// <returns>A task that completes when they are kept.</returns>
    Task Enqueue(string account, IReadOnlyList<QueuedGame> games, CancellationToken cancellation = default);

    /// <summary>Takes games out of those waiting.</summary>
    /// <param name="account">The account name.</param>
    /// <param name="appIds">The games.</param>
    /// <param name="cancellation">Abandons the write.</param>
    /// <returns>A task that completes when they are gone.</returns>
    Task Dequeue(string account, IReadOnlyList<uint> appIds, CancellationToken cancellation = default);

    /// <summary>Remembers that the tree has been added to for a set of picked seeds.</summary>
    /// <param name="account">The account name.</param>
    /// <param name="seeds">The sets remembered.</param>
    /// <param name="cancellation">Abandons the write.</param>
    /// <returns>A task that completes when it is kept.</returns>
    Task SaveExpandedSeeds(string account, IReadOnlyList<string> seeds, CancellationToken cancellation = default);

    /// <summary>Reads what was kept of games to describe them.</summary>
    /// <param name="account">The account name.</param>
    /// <param name="appIds">The games.</param>
    /// <param name="cancellation">Abandons the read.</param>
    /// <returns>What is kept of those there is something of.</returns>
    Task<IReadOnlyDictionary<uint, GameDossier>> LoadDossiers(string account, IReadOnlyList<uint> appIds, CancellationToken cancellation = default);

    /// <summary>Keeps what was read of games.</summary>
    /// <param name="account">The account name.</param>
    /// <param name="dossiers">What was read.</param>
    /// <param name="cancellation">Abandons the write.</param>
    /// <returns>A task that completes when it is kept.</returns>
    Task SaveDossiers(string account, IReadOnlyList<GameDossier> dossiers, CancellationToken cancellation = default);
}

/// <inheritdoc />
/// <param name="databases">The accounts' databases.</param>
internal sealed class DescriptorStore(IAccountDatabases databases) : IDescriptorStore
{
    private readonly string treeName = "descriptor tree";
    private readonly string historyName = "descriptor tree history";

    // Only one tree to return to was kept before the history was, and is read as a history of one.
    private readonly string previousName = "previous descriptor tree";
    private readonly string settingsName = "describing";
    private readonly string lockedName = "locked descriptors";
    private readonly string scoresName = "descriptor scores";
    private readonly string seedsName = "expanded seeds";
    private readonly JsonSerializerOptions options = new() { IgnoreReadOnlyProperties = true, Converters = { new JsonStringEnumConverter() } };

    /// <inheritdoc />
    public async Task<DescriptorState> Load(string account, CancellationToken cancellation = default)
        => await databases.Run(account, Read, cancellation);

    /// <inheritdoc />
    public Task SaveTree(string account, DescriptorTree tree, IReadOnlyList<DescriptorTree> history, CancellationToken cancellation = default)
        => databases.Run(
            account,
            connection => connection.Transact(() =>
            {
                connection.SetDocument(treeName, tree, options);
                connection.SetDocument(historyName, history, options);
                connection.Execute("DELETE FROM documents WHERE name = $0", [previousName]);
            }),
            cancellation);

    /// <inheritdoc />
    public Task SaveLocked(string account, IReadOnlyList<int> locked, CancellationToken cancellation = default)
        => databases.Run(account, connection => connection.SetDocument(lockedName, locked, options), cancellation);

    /// <inheritdoc />
    public Task SaveSetScores(string account, IReadOnlyDictionary<int, int> scores, CancellationToken cancellation = default)
        => databases.Run(account, connection => connection.SetDocument(scoresName, scores, options), cancellation);

    /// <inheritdoc />
    public Task SaveSettings(string account, DescribingSettings settings, CancellationToken cancellation = default)
        => databases.Run(account, connection => connection.SetDocument(settingsName, settings, options), cancellation);

    /// <inheritdoc />
    public Task SaveExpandedSeeds(string account, IReadOnlyList<string> seeds, CancellationToken cancellation = default)
        => databases.Run(account, connection => connection.SetDocument(seedsName, seeds, options), cancellation);

    /// <inheritdoc />
    public Task SaveDescriptions(string account, IReadOnlyList<GameDescription> descriptions, CancellationToken cancellation = default)
        => Keep(account, "descriptions", descriptions.Select(x => (x.AppId, JsonSerializer.Serialize(x, options))), cancellation);

    /// <inheritdoc />
    public Task SaveDossiers(string account, IReadOnlyList<GameDossier> dossiers, CancellationToken cancellation = default)
        => Keep(account, "dossiers", dossiers.Select(x => (x.Game.AppId, JsonSerializer.Serialize(x, options))), cancellation);

    /// <inheritdoc />
    public Task SaveNote(string account, GameNote note, CancellationToken cancellation = default)
        => databases.Run(
            account,
            connection =>
            {
                Prepare(connection);
                if (note.IsEmpty)
                {
                    connection.Execute("DELETE FROM notes WHERE app_id = $0", [note.AppId]);
                }
                else
                {
                    connection.Execute(
                        "INSERT INTO notes (app_id, json) VALUES ($0, $1) ON CONFLICT (app_id) DO UPDATE SET json = excluded.json",
                        [note.AppId, JsonSerializer.Serialize(note, options)]);
                }
            },
            cancellation);

    /// <inheritdoc />
    public Task Enqueue(string account, IReadOnlyList<QueuedGame> games, CancellationToken cancellation = default)
        => databases.Run(
            account,
            connection =>
            {
                Prepare(connection);
                connection.Transact(() =>
                {
                    foreach (QueuedGame game in games)
                    {
                        connection.Execute(
                            "INSERT INTO describe_queue (app_id, priority, place) VALUES ($0, $1, $2) ON CONFLICT (app_id) DO UPDATE SET priority = excluded.priority, place = excluded.place",
                            [game.AppId, (int)game.Priority, game.Order]);
                    }
                });
            },
            cancellation);

    /// <inheritdoc />
    public Task Dequeue(string account, IReadOnlyList<uint> appIds, CancellationToken cancellation = default)
        => databases.Run(
            account,
            connection =>
            {
                Prepare(connection);
                connection.Transact(() =>
                {
                    foreach (uint appId in appIds)
                    {
                        connection.Execute("DELETE FROM describe_queue WHERE app_id = $0", [appId]);
                    }
                });
            },
            cancellation);

    /// <inheritdoc />
    public async Task<IReadOnlyDictionary<uint, GameDossier>> LoadDossiers(string account, IReadOnlyList<uint> appIds, CancellationToken cancellation = default)
        => await databases.Run(
            account,
            connection =>
            {
                Prepare(connection);
                Dictionary<uint, GameDossier> found = [];
                foreach (uint appId in appIds)
                {
                    if (connection.Scalar("SELECT json FROM dossiers WHERE app_id = $0", [appId]) is string json && Parse<GameDossier>(json) is { IsWhole: true } dossier)
                    {
                        found[appId] = dossier;
                    }
                }

                return found;
            },
            cancellation);

    private Task Keep(string account, string table, IEnumerable<(uint AppId, string Json)> rows, CancellationToken cancellation = default)
    {
        List<(uint AppId, string Json)> kept = [.. rows];
        return databases.Run(
            account,
            connection =>
            {
                Prepare(connection);
                connection.Transact(() =>
                {
                    foreach ((uint appId, string json) in kept)
                    {
                        connection.Execute($"INSERT INTO {table} (app_id, json) VALUES ($0, $1) ON CONFLICT (app_id) DO UPDATE SET json = excluded.json", [appId, json]);
                    }
                });
            },
            cancellation);
    }

    private void Prepare(SqliteConnection connection)
        => connection.Execute("""
            CREATE TABLE IF NOT EXISTS descriptions (app_id INTEGER PRIMARY KEY, json TEXT NOT NULL);
            CREATE TABLE IF NOT EXISTS dossiers (app_id INTEGER PRIMARY KEY, json TEXT NOT NULL);
            CREATE TABLE IF NOT EXISTS notes (app_id INTEGER PRIMARY KEY, json TEXT NOT NULL);
            CREATE TABLE IF NOT EXISTS describe_queue (app_id INTEGER PRIMARY KEY, priority INTEGER NOT NULL, place INTEGER NOT NULL);
            """);

    private T? Parse<T>(string json)
        where T : class
    {
        try
        {
            return JsonSerializer.Deserialize<T>(json, options);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private DescriptorState Read(SqliteConnection connection)
    {
        Prepare(connection);

        // What was found of games can be found again, so a damaged row costs only itself.
        List<GameDescription> descriptions = connection.Query("SELECT json FROM descriptions", reader => Parse<GameDescription>(reader.GetString(0)))
            .Where(x => x is { IsWhole: true })
            .Select(x => x!)
            .ToList();
        List<GameNote> notes = connection.Query("SELECT json FROM notes", reader => Parse<GameNote>(reader.GetString(0)))
            .Select(x => x is { IsWhole: true } ? x : throw new InvalidDataException($"The saved notes are damaged, in {connection.DataSource}"))
            .ToList();
        List<QueuedGame> queue = connection.Query(
            "SELECT app_id, priority, place FROM describe_queue",
            reader => new QueuedGame { AppId = (uint)reader.GetInt64(0), Priority = (QueuePriority)reader.GetInt32(1), Order = reader.GetInt64(2) });
        return new()
        {
            Tree = connection.Document<DescriptorTree>(treeName, options, x => x.IsWhole) ?? new(),
            History = connection.Document<List<DescriptorTree>>(historyName, options, x => x.All(tree => tree is { IsWhole: true }))
                ?? (connection.Document<DescriptorTree>(previousName, options, x => x.IsWhole) is DescriptorTree previous ? [previous] : []),
            Locked = connection.Document<List<int>>(lockedName, options, _ => true) ?? [],
            SetScores = connection.Document<Dictionary<int, int>>(scoresName, options, _ => true) ?? [],
            Settings = connection.Document<DescribingSettings>(settingsName, options, _ => true) ?? new(),
            ExpandedSeeds = connection.Document<List<string>>(seedsName, options, x => x.All(seed => seed is not null)) ?? [],
            Descriptions = descriptions,
            Notes = notes,
            Queue = queue
        };
    }
}
