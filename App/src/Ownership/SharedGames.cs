namespace Markwardt.SteamCurator;

/// <summary>Reads the games an account can play through its Steam Family.</summary>
internal interface ISharedGames
{
    /// <summary>Finds the games the rest of the account's family shares with it.</summary>
    /// <param name="messages">A logged on connection's access to Steam's services.</param>
    /// <param name="steamId">The account.</param>
    /// <param name="cancellation">Abandons the read.</param>
    /// <returns>The names of the games by application id, which is empty for an account in no family.</returns>
    /// <exception cref="SteamLibraryException">Steam refused a request.</exception>
    Task<IReadOnlyDictionary<uint, string>> Read(SteamUnifiedMessages messages, ulong steamId, CancellationToken cancellation = default);
}

/// <inheritdoc />
/// <param name="rules">Picks the games that can be played.</param>
internal sealed class SharedGames(IOwnershipRules rules) : ISharedGames
{
    private readonly TimeSpan timeout = TimeSpan.FromSeconds(30);

    /// <inheritdoc />
    public async Task<IReadOnlyDictionary<uint, string>> Read(SteamUnifiedMessages messages, ulong steamId, CancellationToken cancellation = default)
    {
        FamilyGroups families = messages.CreateService<FamilyGroups>();
        CFamilyGroups_GetFamilyGroupForUser_Response membership = await Receive(
            families.GetFamilyGroupForUser(new CFamilyGroups_GetFamilyGroupForUser_Request { steamid = steamId }),
            cancellation);
        if (membership.is_not_member_of_any_group || membership.family_groupid == 0)
        {
            return new Dictionary<uint, string>();
        }

        CFamilyGroups_GetSharedLibraryApps_Response library = await Receive(
            families.GetSharedLibraryApps(new CFamilyGroups_GetSharedLibraryApps_Request
            {
                family_groupid = membership.family_groupid,
                steamid = steamId,
                include_own = false,
                include_excluded = false,
                include_non_games = false,
                language = "english"
            }),
            cancellation);
        return rules.Shared(library.apps);
    }

    private async Task<T> Receive<T>(AsyncJob<SteamUnifiedMessages.ServiceMethodResponse<T>> job, CancellationToken cancellation = default)
        where T : ProtoBuf.IExtensible, new()
    {
        job.Timeout = timeout;
        SteamUnifiedMessages.ServiceMethodResponse<T> response = await job.ToTask().WaitAsync(cancellation);
        return response.Result == EResult.OK ? response.Body : throw new SteamLibraryException($"Steam returned an error: {response.Result}.");
    }
}
