namespace Markwardt.SteamCurator;

/// <summary>Keeps the seeds of each account.</summary>
internal interface ISeedStore
{
    /// <summary>Reads an account's seeds.</summary>
    /// <param name="account">The account name.</param>
    /// <param name="cancellation">Abandons the read.</param>
    /// <returns>The seeds, none if none were saved.</returns>
    /// <exception cref="IOException">The data could not be read.</exception>
    /// <exception cref="UnauthorizedAccessException">Reading it is not permitted.</exception>
    /// <exception cref="InvalidDataException">The data is damaged.</exception>
    Task<SavedSeeds> Load(string account, CancellationToken cancellation = default);

    /// <summary>Replaces an account's seeds.</summary>
    /// <param name="account">The account name.</param>
    /// <param name="seeds">The seeds.</param>
    /// <param name="cancellation">Abandons the write.</param>
    /// <returns>A task that completes when they are saved.</returns>
    /// <exception cref="IOException">The data could not be written.</exception>
    /// <exception cref="UnauthorizedAccessException">Writing it is not permitted.</exception>
    /// <exception cref="InvalidDataException">The data already there is damaged, and was left as it is.</exception>
    Task Save(string account, SavedSeeds seeds, CancellationToken cancellation = default);
}

/// <inheritdoc />
/// <param name="databases">The database of each account.</param>
internal sealed class SeedStore(IAccountDatabases databases) : ISeedStore
{
    private readonly string name = "seeds";
    private readonly JsonSerializerOptions options = new() { IgnoreReadOnlyProperties = true };

    /// <inheritdoc />
    public async Task<SavedSeeds> Load(string account, CancellationToken cancellation = default)
        => await databases.Run(account, Read, cancellation) ?? new();

    /// <inheritdoc />
    public async Task Save(string account, SavedSeeds seeds, CancellationToken cancellation = default)
        => await databases.Run(
            account,
            connection => connection.Transact(() =>
            {
                // Reading first means that damaged data fails the change instead of being written over.
                Read(connection);
                connection.SetDocument(name, seeds, options);
            }),
            cancellation);

    private SavedSeeds? Read(SqliteConnection connection)
        => connection.Document<SavedSeeds>(name, options, x => x.IsWhole);
}
