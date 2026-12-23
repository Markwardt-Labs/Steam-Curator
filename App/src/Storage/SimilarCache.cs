namespace Markwardt.SteamCurator;

/// <summary>
/// Keeps the games the store called similar to a game, in the database of the account in use, so that a search for
/// recommendations does not ask for them again for a few days. The results of searches by tags are kept the same way, under
/// an app id of zero and told apart by their narrowing. It is only a copy, so its failures cost no more than the requests it
/// saves.
/// </summary>
internal interface ISimilarCache
{
    /// <summary>Reads the similar games of a game that were kept recently.</summary>
    /// <param name="appId">The game.</param>
    /// <param name="country">The two letter country code the store was viewed from.</param>
    /// <param name="count">How many games were asked for.</param>
    /// <param name="narrowing">What the games were narrowed by, which is empty when they were not.</param>
    /// <param name="cancellation">Abandons the read.</param>
    /// <returns>The games, closest first, or null if none are kept or they are too old.</returns>
    Task<IReadOnlyList<StoreGame>?> Load(uint appId, string country, int count, string narrowing, CancellationToken cancellation = default);

    /// <summary>Keeps the similar games of a game.</summary>
    /// <param name="appId">The game.</param>
    /// <param name="country">The two letter country code the store was viewed from.</param>
    /// <param name="count">How many games were asked for.</param>
    /// <param name="narrowing">What the games were narrowed by, which is empty when they were not.</param>
    /// <param name="games">The games, closest first.</param>
    /// <param name="cancellation">Abandons the write.</param>
    /// <returns>A task that completes when they are kept.</returns>
    Task Save(uint appId, string country, int count, string narrowing, IReadOnlyList<StoreGame> games, CancellationToken cancellation = default);

    /// <summary>Counts how many of the lists kept recently, of games not narrowed by anything, each game is in.</summary>
    /// <param name="country">The two letter country code the store was viewed from.</param>
    /// <param name="cancellation">Abandons the read.</param>
    /// <returns>The counts, or none if nothing is kept.</returns>
    Task<SimilarFrequencies> Count(string country, CancellationToken cancellation = default);
}

/// <inheritdoc cref="ISimilarCache" />
/// <param name="databases">The accounts' databases.</param>
/// <param name="clock">Tells how old what is kept is.</param>
internal sealed class SimilarCache(IAccountDatabases databases, TimeProvider clock) : ISimilarCache
{
    private readonly TimeSpan lifetime = TimeSpan.FromDays(3);
    private readonly JsonSerializerOptions options = new() { IgnoreReadOnlyProperties = true };

    /// <summary>Initializes a new instance of the <see cref="SimilarCache"/> class.</summary>
    /// <param name="databases">The accounts' databases.</param>
    public SimilarCache(IAccountDatabases databases)
        : this(databases, TimeProvider.System)
    {
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<StoreGame>?> Load(uint appId, string country, int count, string narrowing, CancellationToken cancellation = default)
    {
        if (databases.Current is not string account)
        {
            return null;
        }

        try
        {
            return await databases.Run(account, connection => Read(connection, Key(appId, country, count, narrowing)), cancellation);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or InvalidDataException)
        {
            return null;
        }
    }

    /// <inheritdoc />
    public async Task Save(uint appId, string country, int count, string narrowing, IReadOnlyList<StoreGame> games, CancellationToken cancellation = default)
    {
        if (databases.Current is not string account)
        {
            return;
        }

        try
        {
            await databases.Run(
                account,
                connection =>
                {
                    Prepare(connection);
                    connection.Execute(
                        "INSERT INTO similar (key, country, is_narrowed, saved, ids, json) VALUES ($0, $1, $2, $3, $4, $5) "
                        + "ON CONFLICT (key) DO UPDATE SET country = excluded.country, is_narrowed = excluded.is_narrowed, saved = excluded.saved, ids = excluded.ids, json = excluded.json",
                        [
                            Key(appId, country, count, narrowing),
                            country,
                            narrowing.Length == 0 ? 0 : 1,
                            Now(),
                            string.Join(',', games.Select(x => x.AppId)),
                            JsonSerializer.Serialize(games, options)
                        ]);
                },
                cancellation);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or InvalidDataException)
        {
        }
    }

    /// <inheritdoc />
    public async Task<SimilarFrequencies> Count(string country, CancellationToken cancellation = default)
    {
        SimilarFrequencies none = new() { Lists = 0, Games = new Dictionary<uint, int>() };
        if (databases.Current is not string account)
        {
            return none;
        }

        try
        {
            return await databases.Run(account, connection => Frequencies(connection, country), cancellation);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or InvalidDataException)
        {
            return none;
        }
    }

    private string Key(uint appId, string country, int count, string narrowing)
        => string.Create(CultureInfo.InvariantCulture, $"{appId}|{country}|{count}|{narrowing}");

    private long Now()
        => clock.GetUtcNow().ToUnixTimeSeconds();

    private void Prepare(SqliteConnection connection)
        => connection.Execute("CREATE TABLE IF NOT EXISTS similar (key TEXT PRIMARY KEY, country TEXT NOT NULL, is_narrowed INTEGER NOT NULL, saved INTEGER NOT NULL, ids TEXT NOT NULL, json TEXT NOT NULL)");

    private List<StoreGame>? Read(SqliteConnection connection, string key)
    {
        Prepare(connection);
        long oldest = Now() - (long)lifetime.TotalSeconds;
        if (connection.Scalar("SELECT json FROM similar WHERE key = $0 AND saved > $1", [key, oldest]) is not string json)
        {
            return null;
        }

        try
        {
            return JsonSerializer.Deserialize<List<StoreGame>>(json, options);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private SimilarFrequencies Frequencies(SqliteConnection connection, string country)
    {
        Prepare(connection);
        long oldest = Now() - (long)lifetime.TotalSeconds;
        List<string> lists = connection.Query(
            "SELECT ids FROM similar WHERE country = $0 AND is_narrowed = 0 AND saved > $1",
            reader => reader.GetString(0),
            [country, oldest]);
        Dictionary<uint, int> games = [];
        foreach (string ids in lists)
        {
            foreach (string id in ids.Split(',', StringSplitOptions.RemoveEmptyEntries))
            {
                if (uint.TryParse(id, NumberStyles.None, CultureInfo.InvariantCulture, out uint appId))
                {
                    games[appId] = games.GetValueOrDefault(appId) + 1;
                }
            }
        }

        return new() { Lists = lists.Count, Games = games };
    }
}
