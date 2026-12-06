namespace Markwardt.SteamCurator;

/// <summary>Keeps the games the user tracks and how, separately for each account. Steam has no record of them but the wishlist.</summary>
internal interface ITrackedStore
{
    /// <summary>Reads an account's tracked games.</summary>
    /// <param name="account">The account name.</param>
    /// <param name="cancellation">Abandons the read.</param>
    /// <returns>The level of each game by application id, of which there are none if none were saved.</returns>
    /// <exception cref="IOException">The tracked games could not be read.</exception>
    /// <exception cref="UnauthorizedAccessException">Reading them is not permitted.</exception>
    /// <exception cref="InvalidDataException">What holds them is damaged.</exception>
    Task<IReadOnlyDictionary<uint, Tracking>> Load(string account, CancellationToken cancellation = default);

    /// <summary>Records or removes how a game is tracked.</summary>
    /// <param name="account">The account name.</param>
    /// <param name="appId">The game.</param>
    /// <param name="tracking">The level, or null to stop tracking the game.</param>
    /// <param name="cancellation">Abandons the write.</param>
    /// <returns>A task that completes when the change is saved.</returns>
    /// <exception cref="IOException">The change could not be written.</exception>
    /// <exception cref="UnauthorizedAccessException">Writing it is not permitted.</exception>
    /// <exception cref="InvalidDataException">What holds the tracked games is damaged, and so was left as it is.</exception>
    Task Set(string account, uint appId, Tracking? tracking, CancellationToken cancellation = default);
}

/// <summary>Keeps each account's tracked games in its database.</summary>
/// <param name="databases">The accounts' databases.</param>
internal sealed class TrackedStore(IAccountDatabases databases) : ITrackedStore
{
    private readonly string name = "tracking";
    private readonly string earlierName = "tracked games";
    private readonly JsonSerializerOptions options = new() { Converters = { new JsonStringEnumConverter() } };

    /// <inheritdoc />
    public async Task<IReadOnlyDictionary<uint, Tracking>> Load(string account, CancellationToken cancellation = default)
        => await databases.Run(account, Read, cancellation);

    /// <inheritdoc />
    public Task Set(string account, uint appId, Tracking? tracking, CancellationToken cancellation = default)
        => databases.Run(
            account,
            connection => connection.Transact(() =>
            {
                // Reading first means that damaged data fails the change instead of being written over.
                Dictionary<uint, Tracking> tracked = Read(connection);
                if (tracking is Tracking level)
                {
                    tracked[appId] = level;
                }
                else
                {
                    tracked.Remove(appId);
                }

                connection.SetDocument(name, tracked.OrderBy(x => x.Key).ToDictionary(), options);
            }),
            cancellation);

    // Versions that only knew whether a game was tracked kept a list of them, all of which count as backburner.
    private Dictionary<uint, Tracking> Read(SqliteConnection connection)
        => connection.Document<Dictionary<uint, Tracking>>(name, options, x => x.Values.All(Enum.IsDefined))
            ?? connection.Document<List<uint>>(earlierName, new(), _ => true)?.Distinct().ToDictionary(x => x, _ => Tracking.Backburner)
            ?? [];
}
