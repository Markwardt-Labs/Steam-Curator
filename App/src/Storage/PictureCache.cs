namespace Markwardt.SteamCurator;

/// <summary>
/// Keeps downloaded pictures in the databases of the accounts, each up to a size, past which those longest unused are
/// dropped. It is only a copy, so its failures cost no more than a download.
/// </summary>
internal interface IPictureCache
{
    /// <summary>Gets the account whose database pictures are now kept in, or null if there is none.</summary>
    string? Account { get; }

    /// <summary>Reads a picture.</summary>
    /// <param name="account">The account name.</param>
    /// <param name="url">The picture's address. A picture that changes is given another.</param>
    /// <param name="cancellation">Abandons the read.</param>
    /// <returns>The file as downloaded, or null if it is not kept.</returns>
    Task<byte[]?> Load(string account, string url, CancellationToken cancellation = default);

    /// <summary>Keeps a picture.</summary>
    /// <param name="account">The account name.</param>
    /// <param name="url">The picture's address.</param>
    /// <param name="data">The file as downloaded.</param>
    /// <param name="cancellation">Abandons the write.</param>
    /// <returns>A task that completes when it is kept.</returns>
    Task Save(string account, string url, ReadOnlyMemory<byte> data, CancellationToken cancellation = default);
}

/// <inheritdoc cref="IPictureCache" />
/// <param name="databases">The accounts' databases.</param>
/// <param name="limit">The most bytes of pictures an account's database keeps.</param>
/// <param name="clock">Tells when a picture is used.</param>
internal sealed class PictureCache(IAccountDatabases databases, long limit, TimeProvider clock) : IPictureCache
{
    /// <summary>Initializes a new instance of the <see cref="PictureCache"/> class, keeping up to 300 MB for each account.</summary>
    /// <param name="databases">The accounts' databases.</param>
    public PictureCache(IAccountDatabases databases)
        : this(databases, 300L * 1024 * 1024, TimeProvider.System)
    {
    }

    /// <inheritdoc />
    public string? Account => databases.Current;

    /// <inheritdoc />
    public async Task<byte[]?> Load(string account, string url, CancellationToken cancellation = default)
    {
        try
        {
            return await databases.Run(account, connection => Read(connection, url), cancellation).ConfigureAwait(false);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or InvalidDataException)
        {
            return null;
        }
    }

    /// <inheritdoc />
    public async Task Save(string account, string url, ReadOnlyMemory<byte> data, CancellationToken cancellation = default)
    {
        if (data.Length > limit)
        {
            return;
        }

        try
        {
            await databases.Run(account, connection => connection.Transact(() => Write(connection, url, data.ToArray())), cancellation).ConfigureAwait(false);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or InvalidDataException)
        {
        }
    }

    private long Now()
        => clock.GetUtcNow().ToUnixTimeSeconds();

    private byte[]? Read(SqliteConnection connection, string url)
    {
        if (connection.Scalar("SELECT data FROM pictures WHERE url = $0", [url]) is not byte[] data)
        {
            return null;
        }

        // Noted to the hour only, so that looking at a page again does not write for every picture on it.
        long now = Now();
        connection.Execute("UPDATE pictures SET used = $0 WHERE url = $1 AND used <= $2", [now, url, now - 3600]);
        return data;
    }

    private void Write(SqliteConnection connection, string url, byte[] data)
    {
        connection.Execute(
            "INSERT OR REPLACE INTO pictures (url, size, used, data) VALUES ($0, $1, $2, $3)",
            [url, data.Length, Now(), data]);
        long total = (long)connection.Scalar("SELECT SUM(size) FROM pictures")!;
        if (total <= limit)
        {
            return;
        }

        // Down to somewhat under the limit, so that the next picture does not have to make room again. The one just kept stays.
        long wanted = limit - (limit / 10);
        List<(string Url, long Size)> oldest = connection.Query(
            "SELECT url, size FROM pictures WHERE url <> $0 ORDER BY used, rowid",
            x => (x.GetString(0), x.GetInt64(1)),
            [url]);
        foreach ((string other, long size) in oldest)
        {
            if (total <= wanted)
            {
                break;
            }

            connection.Execute("DELETE FROM pictures WHERE url = $0", [other]);
            total -= size;
        }
    }
}
