namespace Markwardt.SteamCurator;

/// <summary>Keeps each account's custom tags. Steam has no record of them.</summary>
internal interface ICustomTagStore
{
    /// <summary>Reads an account's tags.</summary>
    /// <param name="account">The account name.</param>
    /// <param name="cancellation">Abandons the read.</param>
    /// <returns>The tags, of which there are none if none were saved.</returns>
    /// <exception cref="IOException">The custom tags could not be read.</exception>
    /// <exception cref="UnauthorizedAccessException">Reading them is not permitted.</exception>
    /// <exception cref="InvalidDataException">What holds them is damaged.</exception>
    Task<CustomTagSet> Load(string account, CancellationToken cancellation = default);

    /// <summary>Replaces an account's tags.</summary>
    /// <param name="account">The account name.</param>
    /// <param name="tags">The tags.</param>
    /// <param name="cancellation">Abandons the write.</param>
    /// <returns>A task that completes when they are saved.</returns>
    /// <exception cref="IOException">The custom tags could not be written.</exception>
    /// <exception cref="UnauthorizedAccessException">Writing them is not permitted.</exception>
    /// <exception cref="InvalidDataException">What holds them is damaged, and so was left as it is.</exception>
    Task Save(string account, CustomTagSet tags, CancellationToken cancellation = default);
}

/// <summary>Keeps each account's custom tags in its database.</summary>
/// <param name="databases">The accounts' databases.</param>
/// <param name="earlier">What earlier versions saved.</param>
internal sealed class CustomTagStore(IAccountDatabases databases, IEarlierFiles earlier) : ICustomTagStore
{
    private readonly string name = "custom tags";
    private readonly JsonSerializerOptions options = new() { IgnoreReadOnlyProperties = true };

    /// <inheritdoc />
    public async Task<CustomTagSet> Load(string account, CancellationToken cancellation = default)
    {
        await Import(account, cancellation);
        return await databases.Run(account, Read, cancellation) ?? new();
    }

    /// <inheritdoc />
    public async Task Save(string account, CustomTagSet tags, CancellationToken cancellation = default)
    {
        await Import(account, cancellation);
        await databases.Run(
            account,
            connection => connection.Transact(() =>
            {
                // Reading first means that damaged data fails the change instead of being written over.
                Read(connection);
                connection.SetDocument(name, tags, options);
            }),
            cancellation);
    }

    private CustomTagSet? Read(SqliteConnection connection)
        => connection.Document<CustomTagSet>(name, options, x => x.IsWhole);

    private Task Import(string account, CancellationToken cancellation = default)
        => databases.Import(
            account,
            name,
            () => earlier.CustomTags(account, cancellation),
            (connection, saved) =>
            {
                if (saved is not null)
                {
                    connection.SetDocument(name, saved, options);
                }
            },
            cancellation);
}
