namespace Markwardt.SteamCurator;

/// <summary>
/// Keeps the games the user has dismissed, separately for each account. Steam only knows a dismissed game as ignored, which
/// a Dislike or Hate appraisal does as well, and which the user can also do on Steam itself.
/// </summary>
internal interface IDismissalStore
{
    /// <summary>Reads an account's dismissed games.</summary>
    /// <param name="account">The account name.</param>
    /// <param name="cancellation">Abandons the read.</param>
    /// <returns>The application ids of the games, of which there are none if none were saved.</returns>
    /// <exception cref="IOException">The games could not be read.</exception>
    /// <exception cref="UnauthorizedAccessException">Reading them is not permitted.</exception>
    /// <exception cref="InvalidDataException">What holds them is damaged.</exception>
    Task<IReadOnlySet<uint>> Load(string account, CancellationToken cancellation = default);

    /// <summary>Records or forgets that the user has dismissed a game.</summary>
    /// <param name="account">The account name.</param>
    /// <param name="appId">The game.</param>
    /// <param name="isDismissed">Whether the game is dismissed.</param>
    /// <param name="cancellation">Abandons the write.</param>
    /// <returns>A task that completes when the change is saved.</returns>
    /// <exception cref="IOException">The change could not be written.</exception>
    /// <exception cref="UnauthorizedAccessException">Writing it is not permitted.</exception>
    /// <exception cref="InvalidDataException">What holds the games is damaged, and so was left as it is.</exception>
    Task Set(string account, uint appId, bool isDismissed, CancellationToken cancellation = default);
}

/// <summary>Keeps each account's dismissed games in its database.</summary>
/// <param name="databases">The accounts' databases.</param>
internal sealed class DismissalStore(IAccountDatabases databases) : IDismissalStore
{
    private readonly string name = "dismissed games";
    private readonly JsonSerializerOptions options = new();

    /// <inheritdoc />
    public async Task<IReadOnlySet<uint>> Load(string account, CancellationToken cancellation = default)
        => await databases.Run(account, Read, cancellation);

    /// <inheritdoc />
    public Task Set(string account, uint appId, bool isDismissed, CancellationToken cancellation = default)
        => databases.Run(
            account,
            connection => connection.Transact(() =>
            {
                // Reading first means that damaged data fails the change instead of being written over.
                HashSet<uint> dismissed = Read(connection);
                if (isDismissed)
                {
                    dismissed.Add(appId);
                }
                else
                {
                    dismissed.Remove(appId);
                }

                connection.SetDocument(name, dismissed.Order().ToList(), options);
            }),
            cancellation);

    private HashSet<uint> Read(SqliteConnection connection)
        => connection.Document<List<uint>>(name, options, _ => true)?.ToHashSet() ?? [];
}
