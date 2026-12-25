namespace Markwardt.SteamCurator;

/// <summary>
/// Keeps the games the user has passed, avoided or expelled, separately for each account. Steam only knows a dismissed game as ignored, which
/// a Dislike or Hate appraisal does as well, and which the user can also do on Steam itself.
/// </summary>
internal interface IDismissalStore
{
    /// <summary>Reads an account's dismissed games, whatever the level.</summary>
    /// <param name="account">The account name.</param>
    /// <param name="cancellation">Abandons the read.</param>
    /// <returns>How each game is dismissed, by application id, of which there are none if none were saved.</returns>
    /// <exception cref="IOException">The games could not be read.</exception>
    /// <exception cref="UnauthorizedAccessException">Reading them is not permitted.</exception>
    /// <exception cref="InvalidDataException">What holds them is damaged.</exception>
    Task<IReadOnlyDictionary<uint, Dismissal>> Load(string account, CancellationToken cancellation = default);

    /// <summary>Records or forgets that the user has dismissed a game.</summary>
    /// <param name="account">The account name.</param>
    /// <param name="appId">The game.</param>
    /// <param name="dismissal">How the game is dismissed, or null if it is not.</param>
    /// <param name="cancellation">Abandons the write.</param>
    /// <returns>A task that completes when the change is saved.</returns>
    /// <exception cref="IOException">The change could not be written.</exception>
    /// <exception cref="UnauthorizedAccessException">Writing it is not permitted.</exception>
    /// <exception cref="InvalidDataException">What holds the games is damaged, and so was left as it is.</exception>
    Task Set(string account, uint appId, Dismissal? dismissal, CancellationToken cancellation = default);
}

/// <summary>Keeps each account's dismissed games in its database, a list for each level.</summary>
/// <param name="databases">The accounts' databases.</param>
internal sealed class DismissalStore(IAccountDatabases databases) : IDismissalStore
{
    private readonly string passedName = "passed games";

    // Named from before there were levels, when every game in it was one now called avoided.
    private readonly string avoidedName = "dismissed games";
    private readonly string expelledName = "expelled games";
    private readonly JsonSerializerOptions options = new();

    /// <inheritdoc />
    public async Task<IReadOnlyDictionary<uint, Dismissal>> Load(string account, CancellationToken cancellation = default)
        => await databases.Run(account, Read, cancellation);

    /// <inheritdoc />
    public Task Set(string account, uint appId, Dismissal? dismissal, CancellationToken cancellation = default)
        => databases.Run(
            account,
            connection => connection.Transact(() =>
            {
                // Reading first means that damaged data fails the change instead of being written over.
                Dictionary<uint, Dismissal> saved = Read(connection);
                if (dismissal is Dismissal chosen)
                {
                    saved[appId] = chosen;
                }
                else
                {
                    saved.Remove(appId);
                }

                foreach ((Dismissal level, string name) in Lists())
                {
                    connection.SetDocument(name, saved.Where(x => x.Value == level).Select(x => x.Key).Order().ToList(), options);
                }
            }),
            cancellation);

    private Dictionary<uint, Dismissal> Read(SqliteConnection connection)
    {
        Dictionary<uint, Dismissal> saved = [];
        foreach ((Dismissal level, string name) in Lists())
        {
            foreach (uint appId in connection.Document<List<uint>>(name, options, _ => true) ?? [])
            {
                saved[appId] = level;
            }
        }

        return saved;
    }

    private IReadOnlyList<(Dismissal Level, string Name)> Lists()
        => [(Dismissal.Passed, passedName), (Dismissal.Avoided, avoidedName), (Dismissal.Expelled, expelledName)];
}
