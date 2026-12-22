namespace Markwardt.SteamCurator;

/// <summary>Keeps each account's lists, so that they can be shown before Steam has answered, even after signing out.</summary>
internal interface ILibraryCache
{
    /// <summary>Reads an account's lists.</summary>
    /// <param name="account">The account name.</param>
    /// <param name="cancellation">Abandons the read.</param>
    /// <returns>The lists, or null if none are saved for the account or they cannot be read.</returns>
    Task<LibrarySnapshot?> Load(string account, CancellationToken cancellation = default);

    /// <summary>
    /// Brings an account's saved lists up to date, writing only what differs. Information about games is added to and
    /// never removed, and lists that have not been read, tags of which there are none and an unknown time of reading leave those
    /// saved as they are.
    /// </summary>
    /// <param name="snapshot">The lists.</param>
    /// <param name="cancellation">Abandons the write.</param>
    /// <returns>A task that completes when the lists are saved.</returns>
    /// <exception cref="IOException">The lists could not be written.</exception>
    /// <exception cref="UnauthorizedAccessException">Writing them is not permitted.</exception>
    /// <exception cref="InvalidDataException">What holds them is damaged, and so was left as it is.</exception>
    Task Save(LibrarySnapshot snapshot, CancellationToken cancellation = default);
}

/// <summary>Keeps each account's lists in its database, a row for each game.</summary>
/// <param name="databases">The accounts' databases.</param>
/// <param name="earlier">What earlier versions saved.</param>
internal sealed class LibraryCache(IAccountDatabases databases, IEarlierFiles earlier) : ILibraryCache
{
    // Written with the first lists, and again once the account's earlier file is not wanted any more.
    private readonly string imported = "library";
    private readonly string tags = "store tags";
    private readonly string refreshed = "refreshed";
    private readonly JsonSerializerOptions options = new() { IgnoreReadOnlyProperties = true };

    /// <inheritdoc />
    public async Task<LibrarySnapshot?> Load(string account, CancellationToken cancellation = default)
    {
        try
        {
            await Import(account, cancellation);
            return await databases.Run(account, connection => Read(connection, account), cancellation);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or InvalidDataException or JsonException)
        {
            return null;
        }
    }

    /// <inheritdoc />
    public Task Save(LibrarySnapshot snapshot, CancellationToken cancellation = default)
        => databases.Run(
            snapshot.Account,
            connection => connection.Transact(() =>
            {
                Write(connection, snapshot);

                // What has now been read from Steam must not be gone back on.
                connection.SetMeta($"imported:{imported}", "yes");
            }),
            cancellation);

    private async Task Import(string account, CancellationToken cancellation = default)
    {
        bool isImported = false;
        await databases.Import(
            account,
            imported,
            () => earlier.Library(account, cancellation),
            (connection, snapshot) =>
            {
                if (snapshot is not null)
                {
                    Write(connection, snapshot);
                    isImported = true;
                }
            },
            cancellation);

        // Only once the database has it, and only if it was this account's.
        if (isImported)
        {
            earlier.RemoveLibrary();
        }
    }

    private LibrarySnapshot? Read(SqliteConnection connection, string account)
        => connection.Meta("country") is not string country
            ? null
            : new()
            {
                Account = account,
                Country = country,
                Refreshed = DateTimeOffset.TryParse(connection.Meta(refreshed), CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out DateTimeOffset read) ? read : null,
                Games = Rows<OwnedGame>(connection, "SELECT json FROM owned"),
                Lists = connection.Meta("lists") is null ? null : new() { Wishlist = Listed(connection, "wishlist"), Ignored = Listed(connection, "ignored") },
                Info = Rows<StoreGame>(connection, "SELECT json FROM info"),
                Tags = connection.Document<List<StoreTag>>(tags, options, x => x.All(tag => tag is { Name: not null })) ?? []
            };

    private List<T> Rows<T>(SqliteConnection connection, string sql)
        where T : class
        => connection.Query(sql, x => JsonSerializer.Deserialize<T>(x.GetString(0), options) ?? throw new InvalidDataException($"The saved games are damaged, in {connection.DataSource}"));

    private List<uint> Listed(SqliteConnection connection, string list)
        => connection.Query("SELECT app_id FROM listed WHERE list = $0", x => (uint)x.GetInt64(0), [list]);

    private void Write(SqliteConnection connection, LibrarySnapshot snapshot)
    {
        connection.SetMeta("country", snapshot.Country);
        if (snapshot.Refreshed is DateTimeOffset read)
        {
            connection.SetMeta(refreshed, read.ToString("O", CultureInfo.InvariantCulture));
        }

        Dictionary<uint, string> owned = Keep(connection, "owned", snapshot.Games, x => x.AppId);
        HashSet<uint> held = [.. snapshot.Games.Select(x => x.AppId)];
        foreach (uint gone in owned.Keys.Where(x => !held.Contains(x)))
        {
            connection.Execute("DELETE FROM owned WHERE app_id = $0", [gone]);
        }

        Keep(connection, "info", snapshot.Info, x => x.AppId);

        if (snapshot.Lists is AccountLists lists)
        {
            Replace(connection, "wishlist", lists.Wishlist);
            Replace(connection, "ignored", lists.Ignored);
            connection.SetMeta("lists", "yes");
        }

        if (snapshot.Tags.Count > 0)
        {
            connection.SetDocument(tags, snapshot.Tags, options);
        }
    }

    // Writes the games that differ from what is saved, and gives what was saved. Reading all of it at once costs far less
    // than offering every game to the database, which matters as this is done for every batch of a refresh.
    private Dictionary<uint, string> Keep<T>(SqliteConnection connection, string table, IReadOnlyList<T> games, Func<T, uint> id)
    {
        Dictionary<uint, string> saved = connection.Query($"SELECT app_id, json FROM {table}", x => ((uint)x.GetInt64(0), x.GetString(1))).ToDictionary();
        foreach (T game in games)
        {
            string json = JsonSerializer.Serialize(game, options);
            if (saved.GetValueOrDefault(id(game)) != json)
            {
                connection.Execute(
                    $"INSERT INTO {table} (app_id, json) VALUES ($0, $1) ON CONFLICT (app_id) DO UPDATE SET json = excluded.json",
                    [id(game), json]);
            }
        }

        return saved;
    }

    private void Replace(SqliteConnection connection, string list, IReadOnlyList<uint> appIds)
    {
        HashSet<uint> saved = [.. Listed(connection, list)];
        foreach (uint added in appIds.Distinct().Where(x => !saved.Contains(x)))
        {
            connection.Execute("INSERT INTO listed (list, app_id) VALUES ($0, $1)", [list, added]);
        }

        HashSet<uint> wanted = [.. appIds];
        foreach (uint gone in saved.Where(x => !wanted.Contains(x)))
        {
            connection.Execute("DELETE FROM listed WHERE list = $0 AND app_id = $1", [list, gone]);
        }
    }
}
