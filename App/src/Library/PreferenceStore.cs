namespace Markwardt.SteamCurator;

/// <summary>Keeps each account's preferences.</summary>
internal interface IPreferenceStore
{
    /// <summary>Reads an account's preferences.</summary>
    /// <param name="account">The account name.</param>
    /// <param name="cancellation">Abandons the read.</param>
    /// <returns>The preferences, which are the defaults if none were saved.</returns>
    /// <exception cref="IOException">The preferences could not be read.</exception>
    /// <exception cref="UnauthorizedAccessException">Reading them is not permitted.</exception>
    /// <exception cref="InvalidDataException">What holds them is damaged.</exception>
    Task<Preferences> Load(string account, CancellationToken cancellation = default);

    /// <summary>Replaces an account's preferences.</summary>
    /// <param name="account">The account name.</param>
    /// <param name="preferences">The preferences.</param>
    /// <param name="cancellation">Abandons the write.</param>
    /// <returns>A task that completes when they are saved.</returns>
    /// <exception cref="IOException">The preferences could not be written.</exception>
    /// <exception cref="UnauthorizedAccessException">Writing them is not permitted.</exception>
    /// <exception cref="InvalidDataException">What holds them is damaged, and so was left as it is.</exception>
    Task Save(string account, Preferences preferences, CancellationToken cancellation = default);
}

/// <summary>Keeps each account's preferences in its database.</summary>
/// <param name="databases">The accounts' databases.</param>
internal sealed class PreferenceStore(IAccountDatabases databases) : IPreferenceStore
{
    private readonly string name = "preferences";
    private readonly JsonSerializerOptions options = new();

    /// <inheritdoc />
    public async Task<Preferences> Load(string account, CancellationToken cancellation = default)
        => await databases.Run(account, Read, cancellation) ?? new();

    /// <inheritdoc />
    public Task Save(string account, Preferences preferences, CancellationToken cancellation = default)
        => databases.Run(
            account,
            connection => connection.Transact(() =>
            {
                // Reading first means that damaged data fails the change instead of being written over.
                Read(connection);
                connection.SetDocument(name, preferences, options);
            }),
            cancellation);

    private Preferences? Read(SqliteConnection connection)
        => connection.Document<Preferences>(name, options, _ => true);
}
