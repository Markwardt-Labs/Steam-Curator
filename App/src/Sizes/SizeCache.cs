namespace Markwardt.SteamCurator;

/// <summary>
/// Keeps the install sizes Steam gave, in the database of the account in use, so that they show at once and are not asked for
/// again for a week. It is only a copy, so its failures cost no more than the requests it saves.
/// </summary>
internal interface ISizeCache
{
    /// <summary>Reads the sizes kept of games.</summary>
    /// <param name="appIds">The games.</param>
    /// <param name="cancellation">Abandons the read.</param>
    /// <returns>What is kept, by application id, each with whether it is recent enough not to be asked for again.</returns>
    Task<IReadOnlyDictionary<uint, (long Bytes, bool IsRecent)>> Load(IReadOnlyCollection<uint> appIds, CancellationToken cancellation = default);

    /// <summary>Keeps sizes.</summary>
    /// <param name="sizes">The size in bytes by application id, zero where Steam does not say.</param>
    /// <param name="cancellation">Abandons the write.</param>
    /// <returns>A task that completes when they are kept.</returns>
    Task Save(IReadOnlyDictionary<uint, long> sizes, CancellationToken cancellation = default);
}

/// <inheritdoc cref="ISizeCache" />
/// <param name="databases">The accounts' databases.</param>
/// <param name="clock">Tells how old what is kept is.</param>
internal sealed class SizeCache(IAccountDatabases databases, TimeProvider clock) : ISizeCache
{
    private readonly TimeSpan lifetime = TimeSpan.FromDays(7);

    /// <inheritdoc />
    public async Task<IReadOnlyDictionary<uint, (long Bytes, bool IsRecent)>> Load(IReadOnlyCollection<uint> appIds, CancellationToken cancellation = default)
    {
        Dictionary<uint, (long Bytes, bool IsRecent)> none = [];
        if (databases.Current is not string account || appIds.Count == 0)
        {
            return none;
        }

        try
        {
            return await databases.Run(account, connection => Read(connection, appIds), cancellation);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or InvalidDataException)
        {
            return none;
        }
    }

    /// <inheritdoc />
    public async Task Save(IReadOnlyDictionary<uint, long> sizes, CancellationToken cancellation = default)
    {
        if (databases.Current is not string account || sizes.Count == 0)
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
                    connection.Transact(() =>
                    {
                        foreach ((uint appId, long bytes) in sizes)
                        {
                            connection.Execute(
                                "INSERT INTO sizes (app_id, bytes, saved) VALUES ($0, $1, $2) ON CONFLICT (app_id) DO UPDATE SET bytes = excluded.bytes, saved = excluded.saved",
                                [appId, bytes, Now()]);
                        }
                    });
                },
                cancellation);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or InvalidDataException)
        {
        }
    }

    private long Now()
        => clock.GetUtcNow().ToUnixTimeSeconds();

    private void Prepare(SqliteConnection connection)
        => connection.Execute("CREATE TABLE IF NOT EXISTS sizes (app_id INTEGER PRIMARY KEY, bytes INTEGER NOT NULL, saved INTEGER NOT NULL)");

    private Dictionary<uint, (long Bytes, bool IsRecent)> Read(SqliteConnection connection, IReadOnlyCollection<uint> appIds)
    {
        Prepare(connection);
        long oldest = Now() - (long)lifetime.TotalSeconds;
        Dictionary<uint, (long Bytes, bool IsRecent)> sizes = [];
        foreach (uint appId in appIds)
        {
            foreach ((long bytes, long saved) in connection.Query("SELECT bytes, saved FROM sizes WHERE app_id = $0", reader => (reader.GetInt64(0), reader.GetInt64(1)), [appId]))
            {
                sizes[appId] = (bytes, saved > oldest);
            }
        }

        return sizes;
    }
}
