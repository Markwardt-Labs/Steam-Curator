namespace Markwardt.SteamCurator;

/// <summary>Keeps each account's views.</summary>
internal interface IViewStore
{
    /// <summary>Reads an account's views.</summary>
    /// <param name="account">The account name.</param>
    /// <param name="cancellation">Abandons the read.</param>
    /// <returns>The views, which are only a Default view filtering by nothing if none were saved.</returns>
    /// <exception cref="IOException">The views could not be read.</exception>
    /// <exception cref="UnauthorizedAccessException">Reading them is not permitted.</exception>
    /// <exception cref="InvalidDataException">What holds them is damaged.</exception>
    Task<SavedViews> Load(string account, CancellationToken cancellation = default);

    /// <summary>Replaces an account's views.</summary>
    /// <param name="account">The account name.</param>
    /// <param name="views">The views.</param>
    /// <param name="cancellation">Abandons the write.</param>
    /// <returns>A task that completes when they are saved.</returns>
    /// <exception cref="IOException">The views could not be written.</exception>
    /// <exception cref="UnauthorizedAccessException">Writing them is not permitted.</exception>
    /// <exception cref="InvalidDataException">What holds them is damaged, and so was left as it is.</exception>
    Task Save(string account, SavedViews views, CancellationToken cancellation = default);
}

/// <summary>Keeps each account's views in its database.</summary>
/// <param name="databases">The accounts' databases.</param>
/// <param name="earlier">What earlier versions saved.</param>
internal sealed class ViewStore(IAccountDatabases databases, IEarlierFiles earlier) : IViewStore
{
    private readonly string name = "views";
    private readonly JsonSerializerOptions options = new() { IgnoreReadOnlyProperties = true };

    /// <inheritdoc />
    public async Task<SavedViews> Load(string account, CancellationToken cancellation = default)
    {
        await Import(account, cancellation);
        return await databases.Run(account, Read, cancellation) ?? new();
    }

    /// <inheritdoc />
    public async Task Save(string account, SavedViews views, CancellationToken cancellation = default)
    {
        await Import(account, cancellation);
        await databases.Run(
            account,
            connection => connection.Transact(() =>
            {
                // Reading first means that damaged data fails the change instead of being written over.
                Read(connection);
                connection.SetDocument(name, views, options);
            }),
            cancellation);
    }

    private SavedViews? Read(SqliteConnection connection)
        => connection.Document<SavedViews>(name, options, x => x.IsWhole);

    private Task Import(string account, CancellationToken cancellation = default)
        => databases.Import(
            account,
            name,
            () => earlier.Views(account, cancellation),
            (connection, saved) =>
            {
                if (saved is not null)
                {
                    connection.SetDocument(name, saved, options);
                }
            },
            cancellation);
}
