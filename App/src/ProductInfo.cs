namespace Markwardt.SteamCurator;

/// <summary>Reads Steam's product information.</summary>
internal static class ProductInfoExtensions
{
    extension(SteamApps apps)
    {
        /// <summary>Reads what Steam says of applications and packages.</summary>
        /// <param name="appRequests">The applications.</param>
        /// <param name="packageRequests">The packages.</param>
        /// <param name="cancellation">Abandons the read.</param>
        /// <returns>Steam's answers.</returns>
        /// <exception cref="SteamLibraryException">Steam did not send all of the information.</exception>
        public async Task<IReadOnlyList<SteamApps.PICSProductInfoCallback>> Describe(
            IEnumerable<SteamApps.PICSRequest> appRequests,
            IEnumerable<SteamApps.PICSRequest> packageRequests,
            CancellationToken cancellation = default)
        {
            AsyncJobMultiple<SteamApps.PICSProductInfoCallback> job = apps.PICSGetProductInfo(appRequests, packageRequests);
            job.Timeout = TimeSpan.FromSeconds(30);
            AsyncJobMultiple<SteamApps.PICSProductInfoCallback>.ResultSet result = await job.ToTask().WaitAsync(cancellation);
            return result is { Complete: true, Failed: false, Results: not null }
                ? result.Results
                : throw new SteamLibraryException("Steam did not send all of the product information.");
        }
    }
}
