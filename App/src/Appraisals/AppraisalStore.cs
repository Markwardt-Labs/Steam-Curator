namespace Markwardt.SteamCurator;

/// <summary>Keeps the user's appraisals of games, separately for each account. Steam has no record of them.</summary>
internal interface IAppraisalStore
{
    /// <summary>Reads an account's appraisals.</summary>
    /// <param name="account">The account name.</param>
    /// <param name="cancellation">Abandons the read.</param>
    /// <returns>The appraisals by application id.</returns>
    /// <exception cref="IOException">The appraisals could not be read.</exception>
    /// <exception cref="UnauthorizedAccessException">Reading them is not permitted.</exception>
    /// <exception cref="InvalidDataException">What holds them is damaged.</exception>
    Task<IReadOnlyDictionary<uint, Appraisal>> Load(string account, CancellationToken cancellation = default);

    /// <summary>Records or removes the appraisal of a game.</summary>
    /// <param name="account">The account name.</param>
    /// <param name="appId">The game.</param>
    /// <param name="appraisal">The appraisal, or null to remove it.</param>
    /// <param name="cancellation">Abandons the write.</param>
    /// <returns>A task that completes when the change is saved.</returns>
    /// <exception cref="IOException">The change could not be written.</exception>
    /// <exception cref="UnauthorizedAccessException">Writing it is not permitted.</exception>
    /// <exception cref="InvalidDataException">What holds the appraisals is damaged, and so was left as it is.</exception>
    Task Set(string account, uint appId, Appraisal? appraisal, CancellationToken cancellation = default);
}

/// <summary>Keeps each account's appraisals in its database.</summary>
/// <param name="databases">The accounts' databases.</param>
/// <param name="earlier">What earlier versions saved.</param>
internal sealed class AppraisalStore(IAccountDatabases databases, IEarlierFiles earlier) : IAppraisalStore
{
    /// <inheritdoc />
    public async Task<IReadOnlyDictionary<uint, Appraisal>> Load(string account, CancellationToken cancellation = default)
    {
        await Import(account, cancellation);
        List<(uint AppId, string Name)> rows = await databases.Run(
            account,
            connection => connection.Query("SELECT app_id, appraisal FROM appraisals", x => ((uint)x.GetInt64(0), x.GetString(1))),
            cancellation);

        // One that this version does not know is left in the database.
        Dictionary<uint, Appraisal> appraisals = [];
        foreach ((uint appId, string name) in rows)
        {
            if (Enum.TryParse(name, out Appraisal appraisal) && Enum.IsDefined(appraisal))
            {
                appraisals[appId] = appraisal;
            }
        }

        return appraisals;
    }

    /// <inheritdoc />
    public async Task Set(string account, uint appId, Appraisal? appraisal, CancellationToken cancellation = default)
    {
        await Import(account, cancellation);
        await databases.Run(
            account,
            connection =>
            {
                if (appraisal is Appraisal value)
                {
                    connection.Execute(
                        "INSERT INTO appraisals (app_id, appraisal) VALUES ($0, $1) ON CONFLICT (app_id) DO UPDATE SET appraisal = excluded.appraisal",
                        [appId, value.ToString()]);
                }
                else
                {
                    connection.Execute("DELETE FROM appraisals WHERE app_id = $0", [appId]);
                }
            },
            cancellation);
    }

    private Task Import(string account, CancellationToken cancellation = default)
        => databases.Import(
            account,
            "appraisals",
            () => earlier.Appraisals(account, cancellation),
            (connection, appraisals) =>
            {
                foreach ((uint appId, string name) in appraisals.Where(x => x.Value is not null))
                {
                    connection.Execute("INSERT OR IGNORE INTO appraisals (app_id, appraisal) VALUES ($0, $1)", [appId, name]);
                }
            },
            cancellation);
}
