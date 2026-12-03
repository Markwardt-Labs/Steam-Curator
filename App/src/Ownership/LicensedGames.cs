namespace Markwardt.SteamCurator;

/// <summary>Reads which games licensed packages contain, from Steam's product information.</summary>
internal interface ILicensedGames
{
    /// <summary>Finds the games in an account's packages that are not already known.</summary>
    /// <param name="apps">A logged on connection's access to product information.</param>
    /// <param name="licenses">The licenses to look through.</param>
    /// <param name="known">Applications already known to be owned, which are not read about.</param>
    /// <param name="cancellation">Abandons the read.</param>
    /// <returns>The names of the other games by application id.</returns>
    /// <exception cref="SteamLibraryException">Steam did not send all of the information.</exception>
    Task<IReadOnlyDictionary<uint, string>> Read(SteamApps apps, IReadOnlyList<PackageLicense> licenses, IReadOnlySet<uint> known, CancellationToken cancellation = default);
}

/// <inheritdoc />
/// <param name="rules">Reads the information.</param>
internal sealed class LicensedGames(IOwnershipRules rules) : ILicensedGames
{
    private readonly TimeSpan timeout = TimeSpan.FromSeconds(30);
    private readonly int batchSize = 500;

    /// <inheritdoc />
    public async Task<IReadOnlyDictionary<uint, string>> Read(SteamApps apps, IReadOnlyList<PackageLicense> licenses, IReadOnlySet<uint> known, CancellationToken cancellation = default)
    {
        HashSet<uint> appIds = [];
        foreach (PackageLicense[] batch in licenses.Chunk(batchSize))
        {
            IEnumerable<SteamApps.PICSRequest> packages = batch.Select(x => new SteamApps.PICSRequest(x.PackageId, x.AccessToken));
            foreach (SteamApps.PICSProductInfoCallback.PICSProductInfo package in (await Fetch(apps, [], packages, cancellation)).SelectMany(x => x.Packages.Values))
            {
                appIds.UnionWith(rules.AppIds(package.KeyValues));
            }
        }

        appIds.ExceptWith(known);
        Dictionary<uint, string> games = [];
        foreach (uint[] batch in appIds.Chunk(batchSize))
        {
            List<uint> locked = await Collect(apps, batch.Select(x => new SteamApps.PICSRequest(x)), games, cancellation);
            if (locked.Count > 0)
            {
                // Some applications only describe themselves to holders of a token.
                AsyncJob<SteamApps.PICSTokensCallback> job = apps.PICSGetAccessTokens(locked, []);
                job.Timeout = timeout;
                SteamApps.PICSTokensCallback tokens = await job.ToTask().WaitAsync(cancellation);
                if (tokens.AppTokens.Count > 0)
                {
                    await Collect(apps, tokens.AppTokens.Select(x => new SteamApps.PICSRequest(x.Key, x.Value)), games, cancellation);
                }
            }
        }

        return games;
    }

    // Adds the games described, and returns the applications that need a token to be described.
    private async Task<List<uint>> Collect(SteamApps apps, IEnumerable<SteamApps.PICSRequest> requests, Dictionary<uint, string> games, CancellationToken cancellation = default)
    {
        List<uint> locked = [];
        foreach (SteamApps.PICSProductInfoCallback.PICSProductInfo app in (await Fetch(apps, requests, [], cancellation)).SelectMany(x => x.Apps.Values))
        {
            if (rules.GameName(app.KeyValues) is string name)
            {
                games[app.ID] = name;
            }
            else if (app.MissingToken)
            {
                locked.Add(app.ID);
            }
        }

        return locked;
    }

    private async Task<IReadOnlyList<SteamApps.PICSProductInfoCallback>> Fetch(
        SteamApps apps,
        IEnumerable<SteamApps.PICSRequest> appRequests,
        IEnumerable<SteamApps.PICSRequest> packageRequests,
        CancellationToken cancellation = default)
    {
        AsyncJobMultiple<SteamApps.PICSProductInfoCallback> job = apps.PICSGetProductInfo(appRequests, packageRequests);
        job.Timeout = timeout;
        AsyncJobMultiple<SteamApps.PICSProductInfoCallback>.ResultSet result = await job.ToTask().WaitAsync(cancellation);
        return result is { Complete: true, Failed: false, Results: not null }
            ? result.Results
            : throw new SteamLibraryException("Steam did not send all of the product information.");
    }
}
