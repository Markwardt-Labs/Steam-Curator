namespace Markwardt.SteamCurator;

/// <summary>The SQLite databases kept on this machine, one for each account, holding everything saved of it.</summary>
internal interface IAccountDatabases
{
    /// <summary>Gets the account in use, whose cards and pictures are kept, or null.</summary>
    string? Current { get; }

    /// <summary>Takes an account into use.</summary>
    /// <param name="account">The account name.</param>
    void Use(string account);

    /// <summary>Stops using the account in use and lets go of its database, which stays as it is.</summary>
    void Close();

    /// <summary>Works with an account's database, making it first if there is none.</summary>
    /// <typeparam name="T">What the work gives.</typeparam>
    /// <param name="account">The account name.</param>
    /// <param name="work">The work, which is given an open connection and runs off the caller's thread.</param>
    /// <param name="cancellation">Abandons waiting to start the work.</param>
    /// <returns>What the work gave.</returns>
    /// <exception cref="IOException">The database could not be used.</exception>
    /// <exception cref="UnauthorizedAccessException">Using the database is not permitted.</exception>
    /// <exception cref="InvalidDataException">The database is damaged or of a newer version, and was left as it is.</exception>
    Task<T> Run<T>(string account, Func<SqliteConnection, T> work, CancellationToken cancellation = default);
}

/// <inheritdoc cref="IAccountDatabases" />
/// <param name="directory">The directory the databases are kept under, created when first needed.</param>
internal sealed class AccountDatabases(string directory) : IAccountDatabases
{
    private readonly string folder = Path.Combine(directory, "accounts");

    // Raised with every change to the tables, along with the steps that bring an older database up to it.
    private readonly long version = 1;

    // SQLite takes one writer at a time, and a connection kept waiting by another only sleeps and tries again.
    private readonly SemaphoreSlim gate = new(1, 1);

    /// <inheritdoc />
    public string? Current { get; private set; }

    /// <inheritdoc />
    public void Use(string account)
        => Current = account;

    /// <inheritdoc />
    public void Close()
    {
        if (Current is string account)
        {
            Current = null;
            Release(PathOf(account));
        }
    }

    /// <inheritdoc />
    public async Task<T> Run<T>(string account, Func<SqliteConnection, T> work, CancellationToken cancellation = default)
    {
        string path = PathOf(account);
        await gate.WaitAsync(cancellation).ConfigureAwait(false);
        try
        {
            // SQLite has no asynchronous I/O of its own.
            return await Task.Run(() => Open(path, work), cancellation).ConfigureAwait(false);
        }
        catch (SqliteException exception)
        {
            // So that a file the user has since repaired or replaced is opened anew.
            Release(path);

            // SQLITE_CORRUPT and SQLITE_NOTADB.
            throw exception.SqliteErrorCode is 11 or 26
                ? new InvalidDataException($"The database is damaged: {path}", exception)
                : new IOException($"The database could not be used: {exception.Message}", exception);
        }
        finally
        {
            gate.Release();
        }
    }

    // Steam account names ignore case, and none may name anything but a file in the folder.
    private string PathOf(string account)
    {
        string name = string.Concat(account.ToLowerInvariant().Select(x => char.IsAsciiLetterOrDigit(x) || x is '_' or '-' ? x.ToString() : $"~{(int)x:x4}"));
        return Path.Combine(folder, $"account-{name}.db");
    }

    private string ConnectionString(string path)
        => new SqliteConnectionStringBuilder { DataSource = path }.ToString();

    // Closes the connections kept open for reuse.
    private void Release(string path)
    {
        using SqliteConnection connection = new(ConnectionString(path));
        SqliteConnection.ClearPool(connection);
    }

    private T Open<T>(string path, Func<SqliteConnection, T> work)
    {
        Create(path);
        using SqliteConnection connection = new(ConnectionString(path));
        connection.Open();
        Prepare(connection, path);
        return work(connection);
    }

    // Made here rather than by SQLite, so that it is never readable by others.
    private void Create(string path)
    {
        if (File.Exists(path))
        {
            return;
        }

        // A connection still open to a file that has been removed would keep writing to it.
        Release(path);
        FileStreamOptions options = new() { Mode = FileMode.OpenOrCreate, Access = FileAccess.Write };
        if (OperatingSystem.IsWindows())
        {
            Directory.CreateDirectory(folder);
        }
        else
        {
            UnixFileMode own = UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute;

            // The saved session shares the outer directory.
            Directory.CreateDirectory(directory, own);
            Directory.CreateDirectory(folder, own);
            options.UnixCreateMode = UnixFileMode.UserRead | UnixFileMode.UserWrite;
        }

        using FileStream stream = new(path, options);
    }

    private void Prepare(SqliteConnection connection, string path)
    {
        long found = (long)connection.Scalar("PRAGMA user_version")!;
        if (found > version)
        {
            throw new InvalidDataException($"The database was made by a newer version of the app: {path}");
        }

        if (found == 0)
        {
            connection.Execute("PRAGMA journal_mode = WAL");
            connection.Transact(() => connection.Execute($"""
                CREATE TABLE meta (key TEXT PRIMARY KEY, value TEXT NOT NULL);
                CREATE TABLE documents (name TEXT PRIMARY KEY, json TEXT NOT NULL);
                CREATE TABLE appraisals (app_id INTEGER PRIMARY KEY, appraisal TEXT NOT NULL);
                CREATE TABLE owned (app_id INTEGER PRIMARY KEY, json TEXT NOT NULL);
                CREATE TABLE info (app_id INTEGER PRIMARY KEY, json TEXT NOT NULL);
                CREATE TABLE listed (list TEXT NOT NULL, app_id INTEGER NOT NULL, PRIMARY KEY (list, app_id));
                CREATE TABLE cards (app_id INTEGER PRIMARY KEY, json TEXT NOT NULL);
                CREATE TABLE pictures (url TEXT PRIMARY KEY, size INTEGER NOT NULL, used INTEGER NOT NULL, data BLOB NOT NULL);
                CREATE INDEX pictures_used ON pictures (used, size);
                PRAGMA user_version = {version};
                """));
        }

        // Safe with a write ahead log, and spares a flush to disk for every change.
        connection.Execute("PRAGMA synchronous = NORMAL");
    }
}
