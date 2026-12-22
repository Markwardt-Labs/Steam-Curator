namespace Markwardt.SteamCurator;

/// <summary>Reads how much space applications take to install, from Steam's product information.</summary>
internal interface ISizeReader
{
    /// <summary>Reads the sizes of applications.</summary>
    /// <param name="apps">A logged on connection's access to product information.</param>
    /// <param name="appIds">The applications.</param>
    /// <param name="cancellation">Abandons the read.</param>
    /// <returns>The size in bytes of every application asked about, zero where Steam does not say.</returns>
    /// <exception cref="SteamLibraryException">Steam did not send all of the information.</exception>
    Task<IReadOnlyDictionary<uint, long>> Read(SteamApps apps, IReadOnlyCollection<uint> appIds, CancellationToken cancellation = default);
}

/// <inheritdoc />
/// <param name="rules">Reads the information.</param>
/// <param name="system">The system games would be installed on, as Steam names it.</param>
internal sealed class SizeReader(IInstallSizeRules rules, string system) : ISizeReader
{
    private readonly TimeSpan timeout = TimeSpan.FromSeconds(30);

    /// <inheritdoc />
    public async Task<IReadOnlyDictionary<uint, long>> Read(SteamApps apps, IReadOnlyCollection<uint> appIds, CancellationToken cancellation = default)
    {
        Dictionary<uint, long> sizes = appIds.Distinct().ToDictionary(x => x, _ => 0L);
        List<uint> locked = await Collect(apps, sizes.Keys.Select(x => new SteamApps.PICSRequest(x)).ToList(), sizes, cancellation);
        if (locked.Count > 0)
        {
            // Some applications only describe themselves to holders of a token.
            AsyncJob<SteamApps.PICSTokensCallback> job = apps.PICSGetAccessTokens(locked, []);
            job.Timeout = timeout;
            SteamApps.PICSTokensCallback tokens = await job.ToTask().WaitAsync(cancellation);
            if (tokens.AppTokens.Count > 0)
            {
                await Collect(apps, tokens.AppTokens.Select(x => new SteamApps.PICSRequest(x.Key, x.Value)).ToList(), sizes, cancellation);
            }
        }

        return sizes;
    }

    // Takes the sizes described, and returns the applications that need a token to be described.
    private async Task<List<uint>> Collect(SteamApps apps, IReadOnlyList<SteamApps.PICSRequest> requests, Dictionary<uint, long> sizes, CancellationToken cancellation = default)
    {
        List<uint> locked = [];
        foreach (SteamApps.PICSProductInfoCallback.PICSProductInfo app in (await apps.Describe(requests, [], cancellation)).SelectMany(x => x.Apps.Values))
        {
            if (app.MissingToken)
            {
                locked.Add(app.ID);
            }
            else
            {
                sizes[app.ID] = rules.Size(app.KeyValues, system);
            }
        }

        return locked;
    }
}
