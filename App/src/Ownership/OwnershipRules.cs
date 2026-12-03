namespace Markwardt.SteamCurator;

/// <summary>Decides which games belong in an account's library.</summary>
internal interface IOwnershipRules
{
    /// <summary>Picks the licenses that give the account something of its own.</summary>
    /// <param name="licenses">Every license Steam lists for the account.</param>
    /// <param name="accountId">The account.</param>
    /// <returns>The licenses that are the account's own and in force.</returns>
    IReadOnlyList<PackageLicense> Held(IEnumerable<PackageLicense> licenses, uint accountId);

    /// <summary>Reads which applications a package makes owned.</summary>
    /// <param name="package">Steam's information about the package.</param>
    /// <returns>The application ids, which is empty for a package that only lends them.</returns>
    IReadOnlyList<uint> AppIds(KeyValue package);

    /// <summary>Reads the name of an application that is a game.</summary>
    /// <param name="app">Steam's information about the application.</param>
    /// <returns>The name, or null if it is not a game or the information does not say.</returns>
    string? GameName(KeyValue app);

    /// <summary>Picks, from a family's shared library, the games that can be played.</summary>
    /// <param name="apps">Steam's list of the library.</param>
    /// <returns>The names of the games by application id.</returns>
    IReadOnlyDictionary<uint, string> Shared(IEnumerable<CFamilyGroups_GetSharedLibraryApps_Response.SharedApp> apps);

    /// <summary>Adds to Steam's list of owned games those it left out and those shared with the account.</summary>
    /// <param name="reported">The games Steam listed.</param>
    /// <param name="licensed">The names of the licensed games it did not list.</param>
    /// <param name="shared">The names of the games shared with the account. One it also owns counts as owned.</param>
    /// <param name="times">The account's playtime records.</param>
    /// <returns>All the games, sorted by name.</returns>
    IReadOnlyList<OwnedGame> Merge(
        IReadOnlyList<OwnedGame> reported,
        IReadOnlyDictionary<uint, string> licensed,
        IReadOnlyDictionary<uint, string> shared,
        IEnumerable<CPlayer_GetLastPlayedTimes_Response.Game> times);
}

/// <inheritdoc />
internal sealed class OwnershipRules : IOwnershipRules
{
    // The package every account holds, which names free tools and the like rather than anything acquired.
    private readonly uint everyonesPackage = 0;
    private readonly ELicenseFlags notInForce = ELicenseFlags.Pending | ELicenseFlags.Expired | ELicenseFlags.CancelledByUser | ELicenseFlags.CancelledByAdmin
        | ELicenseFlags.CancelledByFriendlyFraudLock | ELicenseFlags.CancelledByPartner | ELicenseFlags.NotActivated | ELicenseFlags.Borrowed;

    /// <inheritdoc />
    public IReadOnlyList<PackageLicense> Held(IEnumerable<PackageLicense> licenses, uint accountId)
        => licenses
            .Where(x => x.PackageId != everyonesPackage && x.OwnerAccountId == accountId && (x.Flags & notInForce) == 0)
            .DistinctBy(x => x.PackageId)
            .ToList();

    /// <inheritdoc />
    public IReadOnlyList<uint> AppIds(KeyValue package)
        => package["extended"]["freeweekend"].Value is "1" or "true"
            ? []
            : package["appids"].Children.Select(x => x.AsUnsignedInteger()).Where(x => x != 0).ToList();

    /// <inheritdoc />
    public string? GameName(KeyValue app)
    {
        KeyValue common = app["common"];

        // Steam writes the type with and without a capital.
        return string.Equals(common["type"].Value, "game", StringComparison.OrdinalIgnoreCase) && !string.IsNullOrWhiteSpace(common["name"].Value)
            ? common["name"].Value
            : null;
    }

    /// <inheritdoc />
    public IReadOnlyDictionary<uint, string> Shared(IEnumerable<CFamilyGroups_GetSharedLibraryApps_Response.SharedApp> apps)
        => apps
            .Where(x => x.exclude_reason == ESharedLibraryExcludeReason.k_ESharedLibrary_Included && x.app_type == EProtoAppType.k_EAppTypeGame && x.appid != 0)
            .DistinctBy(x => x.appid)
            .ToDictionary(x => x.appid, x => string.IsNullOrWhiteSpace(x.name) ? $"App {x.appid}" : x.name);

    /// <inheritdoc />
    public IReadOnlyList<OwnedGame> Merge(
        IReadOnlyList<OwnedGame> reported,
        IReadOnlyDictionary<uint, string> licensed,
        IReadOnlyDictionary<uint, string> shared,
        IEnumerable<CPlayer_GetLastPlayedTimes_Response.Game> times)
    {
        Dictionary<uint, CPlayer_GetLastPlayedTimes_Response.Game> played = times.DistinctBy(x => x.appid).ToDictionary(x => (uint)x.appid);
        HashSet<uint> listed = reported.Select(x => x.AppId).ToHashSet();

        OwnedGame Added(uint appId, string name, bool isShared)
        {
            CPlayer_GetLastPlayedTimes_Response.Game? record = played.GetValueOrDefault(appId);
            return new()
            {
                AppId = appId,
                Name = name,
                IsShared = isShared,
                Playtime = TimeSpan.FromMinutes(record?.playtime_forever ?? 0),
                LastPlayed = record is null || record.last_playtime == 0 ? null : DateTimeOffset.FromUnixTimeSeconds(record.last_playtime)
            };
        }

        return reported
            .Concat(licensed.Where(x => !listed.Contains(x.Key)).Select(x => Added(x.Key, x.Value, false)))
            .Concat(shared.Where(x => !listed.Contains(x.Key) && !licensed.ContainsKey(x.Key)).Select(x => Added(x.Key, x.Value, true)))
            .OrderBy(x => x.Name, StringComparer.CurrentCultureIgnoreCase)
            .ToList();
    }
}
