namespace Markwardt.SteamCurator;

/// <summary>Reads the games a Steam account owns or has shared with it.</summary>
internal interface ISteamLibrary
{
    /// <summary>Signs in to Steam with a password, only to obtain a session, and disconnects.</summary>
    /// <param name="username">The account name.</param>
    /// <param name="password">The account password. It is never stored.</param>
    /// <param name="authenticator">Answers Steam Guard challenges.</param>
    /// <param name="progress">Receives a description of each stage.</param>
    /// <param name="cancellation">Abandons the sign in.</param>
    /// <returns>The session that can sign in again.</returns>
    /// <exception cref="SteamLibraryException">Steam could not be reached or refused the sign in.</exception>
    /// <exception cref="OperationCanceledException">The sign in was canceled.</exception>
    Task<SteamSession> SignIn(string username, string password, IAuthenticator authenticator, IProgress<string>? progress = null, CancellationToken cancellation = default);

    /// <summary>Signs in to Steam with a session, reads the owned and shared games and disconnects.</summary>
    /// <param name="session">The session from an earlier sign in.</param>
    /// <param name="progress">Receives a description of each stage.</param>
    /// <param name="early">
    /// Receives, on the caller's context and before the slower lookups, the web sign in and the games Steam reports as
    /// owned. The games it leaves out and the shared ones are only in the result.
    /// </param>
    /// <param name="cancellation">Abandons the sign in.</param>
    /// <returns>All the games and the web sign in.</returns>
    /// <exception cref="SteamLibraryException">
    /// Steam could not be reached or refused a request. <see cref="SteamLibraryException.IsSessionRejected"/> tells
    /// whether the session is no longer usable.
    /// </exception>
    /// <exception cref="OperationCanceledException">The sign in was canceled.</exception>
    Task<SteamSignIn> Resume(SteamSession session, IProgress<string>? progress = null, Action<SteamSignIn>? early = null, CancellationToken cancellation = default);

    /// <summary>
    /// Signs in to Steam with a session, reads only the games the account owns, by Steam's list and by its licenses, and disconnects. It
    /// leaves out the shared games and the web sign in, so that it is quick enough to repeat while waiting for a purchase to show.
    /// </summary>
    /// <param name="session">The session from an earlier sign in.</param>
    /// <param name="cancellation">Abandons the sign in.</param>
    /// <returns>The owned games. A lookup that fails costs only its own games.</returns>
    /// <exception cref="SteamLibraryException">
    /// Steam could not be reached or refused a request. <see cref="SteamLibraryException.IsSessionRejected"/> tells
    /// whether the session is no longer usable.
    /// </exception>
    /// <exception cref="OperationCanceledException">The sign in was canceled.</exception>
    Task<IReadOnlyList<OwnedGame>> ReadOwned(SteamSession session, CancellationToken cancellation = default);

    /// <summary>Signs in to Steam with a session, only to sign in to the store's website, and disconnects.</summary>
    /// <param name="session">The session from an earlier sign in.</param>
    /// <param name="cancellation">Abandons the sign in.</param>
    /// <returns>The web sign in, or null if Steam did not issue one.</returns>
    /// <exception cref="SteamLibraryException">
    /// Steam could not be reached or refused a request. <see cref="SteamLibraryException.IsSessionRejected"/> tells
    /// whether the session is no longer usable.
    /// </exception>
    /// <exception cref="OperationCanceledException">The sign in was canceled.</exception>
    Task<WebSignIn?> SignInToStore(SteamSession session, CancellationToken cancellation = default);

    /// <summary>
    /// Connects to Steam without signing in to any account, reads how much space games take to install and disconnects.
    /// </summary>
    /// <param name="appIds">The games.</param>
    /// <param name="cancellation">Abandons the read.</param>
    /// <returns>The size in bytes of every game asked about, zero where Steam does not say.</returns>
    /// <exception cref="SteamLibraryException">Steam could not be reached or refused a request.</exception>
    /// <exception cref="OperationCanceledException">The read was canceled.</exception>
    Task<IReadOnlyDictionary<uint, long>> ReadSizes(IReadOnlyCollection<uint> appIds, CancellationToken cancellation = default);
}

/// <inheritdoc />
internal sealed class SteamLibrary : ISteamLibrary
{
    private readonly TimeSpan timeout = TimeSpan.FromSeconds(30);
    private readonly int connectionAttempts = 5;
    private readonly IOwnershipRules ownership = new OwnershipRules();
    private readonly ILicensedGames licensedGames = new LicensedGames(new OwnershipRules());
    private readonly ISharedGames sharedGames = new SharedGames(new OwnershipRules());
    private readonly ISizeReader sizeReader = new SizeReader(new InstallSizeRules(), OperatingSystem.IsWindows() ? "windows" : OperatingSystem.IsMacOS() ? "macos" : "linux");

    /// <inheritdoc />
    public Task<SteamSession> SignIn(string username, string password, IAuthenticator authenticator, IProgress<string>? progress = null, CancellationToken cancellation = default)
        => Connect(
            async (client, _, _, abandon) =>
            {
                progress?.Report("Signing in...");
                CredentialsAuthSession authSession = await client.Authentication.BeginAuthSessionViaCredentialsAsync(new AuthSessionDetails
                {
                    Username = username,
                    Password = password,
                    Authenticator = authenticator,
                    DeviceFriendlyName = "Steam Curator",
                    IsPersistentSession = true
                }).WaitAsync(abandon);

                // The authenticator's prompts take no token, so the outer wait is what abandons a pending prompt.
                AuthPollResult auth = await authSession.PollingWaitForResultAsync(abandon).WaitAsync(abandon);
                return new SteamSession { AccountName = auth.AccountName, RefreshToken = auth.RefreshToken };
            },
            progress,
            cancellation);

    /// <inheritdoc />
    public Task<SteamSignIn> Resume(SteamSession session, IProgress<string>? progress = null, Action<SteamSignIn>? early = null, CancellationToken cancellation = default)
        => Connect((client, loggedOn, licenses, abandon) => Load(client, loggedOn, licenses, session, progress, early, abandon), progress, cancellation);

    /// <inheritdoc />
    public Task<IReadOnlyList<OwnedGame>> ReadOwned(SteamSession session, CancellationToken cancellation = default)
        => Connect((client, loggedOn, licenses, abandon) => LoadOwned(client, loggedOn, licenses, session, abandon), null, cancellation);

    /// <inheritdoc />
    public Task<WebSignIn?> SignInToStore(SteamSession session, CancellationToken cancellation = default)
        => Connect(
            async (client, loggedOn, _, abandon) =>
            {
                SteamUser user = client.GetHandler<SteamUser>()!;
                SteamUser.LoggedOnCallback logon = await LogOn(user, loggedOn, session, null, abandon);
                WebSignIn? web = await SignInToWeb(client, logon.ClientSteamID!, session.RefreshToken, abandon);
                user.LogOff();
                return web;
            },
            null,
            cancellation);

    /// <inheritdoc />
    public Task<IReadOnlyDictionary<uint, long>> ReadSizes(IReadOnlyCollection<uint> appIds, CancellationToken cancellation = default)
        => Connect((client, loggedOn, _, abandon) => LoadSizes(client, loggedOn, appIds, abandon), null, cancellation);

    /// <summary>Converts Steam's response entries to games sorted by name.</summary>
    /// <param name="games">The entries Steam returned.</param>
    /// <returns>The games.</returns>
    public IReadOnlyList<OwnedGame> Convert(IEnumerable<CPlayer_GetOwnedGames_Response.Game> games)
        => games
            .Select(game => new OwnedGame
            {
                AppId = (uint)game.appid,
                Name = string.IsNullOrWhiteSpace(game.name) ? $"App {game.appid}" : game.name,
                Playtime = TimeSpan.FromMinutes(game.playtime_forever),
                LastPlayed = game.rtime_last_played == 0 ? null : DateTimeOffset.FromUnixTimeSeconds(game.rtime_last_played)
            })
            .OrderBy(game => game.Name, StringComparer.CurrentCultureIgnoreCase)
            .ToList();

    // The use is handed the connected client and the logon answer and license list, which arrive only if it logs on.
    private async Task<T> Connect<T>(
        Func<SteamClient, Task<SteamUser.LoggedOnCallback>, Task<IReadOnlyList<PackageLicense>>, CancellationToken, Task<T>> use,
        IProgress<string>? progress,
        CancellationToken cancellation = default)
    {
        cancellation.ThrowIfCancellationRequested();

        // WebSocket only: the TCP servers SteamKit otherwise falls back to often accept a connection and then stall.
        SteamClient client = new(SteamConfiguration.Create(builder => builder.WithProtocolTypes(ProtocolTypes.WebSocket)));
        CallbackManager callbacks = new(client);

        // True once the current attempt connects, false if it is dropped first.
        TaskCompletionSource<bool> connection = new(TaskCreationOptions.RunContinuationsAsynchronously);
        TaskCompletionSource<SteamUser.LoggedOnCallback> loggedOn = new(TaskCreationOptions.RunContinuationsAsynchronously);

        // Steam sends this unasked after a logon.
        TaskCompletionSource<IReadOnlyList<PackageLicense>> licenses = new(TaskCreationOptions.RunContinuationsAsynchronously);

        // Canceled by the caller or by losing the connection, so that no wait below outlives either.
        using CancellationTokenSource session = CancellationTokenSource.CreateLinkedTokenSource(cancellation);
        using CancellationTokenSource pumping = new();
        using IDisposable onConnected = callbacks.Subscribe<SteamClient.ConnectedCallback>(_ => connection.TrySetResult(true));
        using IDisposable onDisconnected = callbacks.Subscribe<SteamClient.DisconnectedCallback>(_ =>
        {
            if (!connection.TrySetResult(false))
            {
                session.Cancel();
            }
        });
        using IDisposable onLoggedOn = callbacks.Subscribe<SteamUser.LoggedOnCallback>(callback => loggedOn.TrySetResult(callback));
        using IDisposable onLicenses = callbacks.Subscribe<SteamApps.LicenseListCallback>(callback =>
        {
            if (callback.Result == EResult.OK)
            {
                licenses.TrySetResult(callback.LicenseList
                    .Select(x => new PackageLicense { PackageId = x.PackageID, OwnerAccountId = x.OwnerAccountID, Flags = x.LicenseFlags, AccessToken = x.AccessToken })
                    .ToList());
            }
        });
        using IDisposable onLoggedOff = callbacks.Subscribe<SteamUser.LoggedOffCallback>(_ => session.Cancel());

        Task pump = Pump(callbacks, pumping.Token);
        try
        {
            progress?.Report("Connecting to Steam...");

            // Some of Steam's servers refuse or drop connections, and each attempt may pick another one.
            // Only the connection is retried: no credentials have been sent yet.
            bool isConnected = false;
            for (int attempt = 0; attempt < connectionAttempts && !isConnected; attempt++)
            {
                connection = new(TaskCreationOptions.RunContinuationsAsynchronously);
                client.Connect();
                isConnected = await connection.Task.WaitAsync(timeout, session.Token);
            }

            if (!isConnected)
            {
                throw new SteamLibraryException("Could not connect to Steam. Check your network and try again.");
            }

            return await use(client, loggedOn.Task, licenses.Task, session.Token);
        }
        catch (AuthenticationException exception)
        {
            throw SteamLibraryException.FromResult(exception.Result, exception);
        }
        catch (OperationCanceledException exception) when (!cancellation.IsCancellationRequested)
        {
            throw new SteamLibraryException("Steam did not respond or the connection was lost. Try again.", exception);
        }
        catch (Exception exception) when (exception is TimeoutException or AsyncJobFailedException)
        {
            throw new SteamLibraryException("Steam did not respond in time. Try again.", exception);
        }
        finally
        {
            // Off the caller's context, since closing the socket can block.
            await Task.Run(() => Disconnect(client), CancellationToken.None);
            await pumping.CancelAsync();
            await pump.ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
        }
    }

    private async Task<SteamSignIn> Load(
        SteamClient client,
        Task<SteamUser.LoggedOnCallback> loggedOn,
        Task<IReadOnlyList<PackageLicense>> licenses,
        SteamSession session,
        IProgress<string>? progress,
        Action<SteamSignIn>? early,
        CancellationToken cancellation = default)
    {
        SteamUser user = client.GetHandler<SteamUser>()!;
        SteamUnifiedMessages messages = client.GetHandler<SteamUnifiedMessages>()!;
        SteamUser.LoggedOnCallback logon = await LogOn(user, loggedOn, session, progress, cancellation);
        IReadOnlyList<OwnedGame> reported = await Reported(messages, logon.ClientSteamID!, progress, cancellation);
        SteamSignIn first = new()
        {
            Games = reported,
            Web = await SignInToWeb(client, logon.ClientSteamID!, session.RefreshToken, cancellation),
            Country = string.IsNullOrEmpty(logon.IPCountryCode) ? "US" : logon.IPCountryCode
        };
        cancellation.ThrowIfCancellationRequested();
        early?.Invoke(first);

        progress?.Report("Checking your licenses and shared games...");
        (IReadOnlyList<OwnedGame> games, string? problem) = await Complete(
            reported,
            licenses,
            logon.ClientSteamID!,
            client.GetHandler<SteamApps>()!,
            messages,
            true,
            cancellation);
        user.LogOff();
        return first with { Games = games, Problem = problem };
    }

    private async Task<SteamUser.LoggedOnCallback> LogOn(SteamUser user, Task<SteamUser.LoggedOnCallback> loggedOn, SteamSession session, IProgress<string>? progress, CancellationToken cancellation = default)
    {
        progress?.Report("Signing in...");
        user.LogOn(new SteamUser.LogOnDetails
        {
            Username = session.AccountName,
            AccessToken = session.RefreshToken,
            ShouldRememberPassword = true,

            // A distinct id keeps this logon from replacing a Steam client running on the same machine.
            LoginID = (uint)Random.Shared.Next(1, int.MaxValue)
        });

        SteamUser.LoggedOnCallback logon;
        try
        {
            logon = await loggedOn.WaitAsync(timeout, cancellation);
        }
        catch (OperationCanceledException) when (loggedOn.IsCompletedSuccessfully)
        {
            // Steam drops the connection right after refusing a logon, and the refusal says more than the drop.
            logon = await loggedOn;
        }

        if (logon.Result != EResult.OK)
        {
            throw SteamLibraryException.FromSessionResult(logon.Result);
        }

        return logon;
    }

    private async Task<IReadOnlyList<OwnedGame>> Reported(SteamUnifiedMessages messages, SteamID steamId, IProgress<string>? progress, CancellationToken cancellation = default)
    {
        progress?.Report("Loading owned games...");
        Player player = messages.CreateService<Player>();
        SteamUnifiedMessages.ServiceMethodResponse<CPlayer_GetOwnedGames_Response> response = await player.GetOwnedGames(new CPlayer_GetOwnedGames_Request
        {
            steamid = steamId.ConvertToUInt64(),
            include_appinfo = true,
            include_played_free_games = true,
            skip_unvetted_apps = false,
            language = "english"
        }).ToTask().WaitAsync(cancellation);

        if (response.Result != EResult.OK)
        {
            throw SteamLibraryException.FromResult(response.Result);
        }

        return Convert(response.Body.games);
    }

    private async Task<IReadOnlyList<OwnedGame>> LoadOwned(
        SteamClient client,
        Task<SteamUser.LoggedOnCallback> loggedOn,
        Task<IReadOnlyList<PackageLicense>> licenses,
        SteamSession session,
        CancellationToken cancellation = default)
    {
        SteamUser user = client.GetHandler<SteamUser>()!;
        SteamUnifiedMessages messages = client.GetHandler<SteamUnifiedMessages>()!;
        SteamUser.LoggedOnCallback logon = await LogOn(user, loggedOn, session, null, cancellation);
        IReadOnlyList<OwnedGame> reported = await Reported(messages, logon.ClientSteamID!, null, cancellation);
        (IReadOnlyList<OwnedGame> games, _) = await Complete(reported, licenses, logon.ClientSteamID!, client.GetHandler<SteamApps>()!, messages, false, cancellation);
        user.LogOff();
        return games;
    }

    private async Task<IReadOnlyDictionary<uint, long>> LoadSizes(
        SteamClient client,
        Task<SteamUser.LoggedOnCallback> loggedOn,
        IReadOnlyCollection<uint> appIds,
        CancellationToken cancellation = default)
    {
        SteamUser user = client.GetHandler<SteamUser>()!;

        // What anyone may read, so the user's account is left out of it.
        user.LogOnAnonymous();
        SteamUser.LoggedOnCallback logon = await loggedOn.WaitAsync(timeout, cancellation);
        if (logon.Result != EResult.OK)
        {
            throw new SteamLibraryException($"Steam returned an error: {logon.Result}.");
        }

        IReadOnlyDictionary<uint, long> sizes = await sizeReader.Read(client.GetHandler<SteamApps>()!, appIds, cancellation);
        user.LogOff();
        return sizes;
    }

    // Steam's list of owned games leaves some out and has none that are only shared, so both are looked up as well.
    // Each lookup that fails costs only its own games.
    private async Task<(IReadOnlyList<OwnedGame> Games, string? Problem)> Complete(
        IReadOnlyList<OwnedGame> reported,
        Task<IReadOnlyList<PackageLicense>> licenses,
        SteamID steamId,
        SteamApps apps,
        SteamUnifiedMessages messages,
        bool includesShared,
        CancellationToken cancellation = default)
    {
        List<string> problems = [];
        IReadOnlyDictionary<uint, string> none = new Dictionary<uint, string>();
        IReadOnlyDictionary<uint, string> licensed = await Attempt(
            async () => await licensedGames.Read(
                apps,
                ownership.Held(await licenses.WaitAsync(timeout, cancellation), steamId.AccountID),
                reported.Select(x => x.AppId).ToHashSet(),
                cancellation),
            none,
            "Some owned games may be missing, because your licenses could not be checked.",
            problems,
            cancellation);
        IReadOnlyDictionary<uint, string> shared = !includesShared ? none : await Attempt(
            () => sharedGames.Read(messages, steamId.ConvertToUInt64(), cancellation),
            none,
            "Shared games are missing, because your Steam Family could not be read.",
            problems,
            cancellation);
        IReadOnlyList<CPlayer_GetLastPlayedTimes_Response.Game> times = licensed.Count + shared.Count == 0
            ? []
            : await Attempt(
                () => ReadPlayTimes(messages.CreateService<Player>(), cancellation),
                [],
                "The playtime of some games could not be read.",
                problems,
                cancellation);

        return (
            ownership.Merge(reported, licensed, shared, times),
            problems.Count == 0 ? null : $"{string.Join(" ", problems)} Press F5 to try again.");
    }

    private async Task<T> Attempt<T>(Func<Task<T>> read, T fallback, string problem, List<string> problems, CancellationToken cancellation = default)
    {
        try
        {
            return await read();
        }
        catch (Exception exception) when (!cancellation.IsCancellationRequested)
        {
            // Steam's own reason helps to tell a refusal from a passing failure.
            problems.Add(exception is SteamLibraryException ? $"{problem} {exception.Message}" : problem);
            return fallback;
        }
    }

    private async Task<IReadOnlyList<CPlayer_GetLastPlayedTimes_Response.Game>> ReadPlayTimes(Player player, CancellationToken cancellation = default)
    {
        SteamUnifiedMessages.ServiceMethodResponse<CPlayer_GetLastPlayedTimes_Response> response =
            await player.ClientGetLastPlayedTimes(new CPlayer_GetLastPlayedTimes_Request { min_last_played = 0 }).ToTask().WaitAsync(cancellation);
        return response.Result == EResult.OK ? response.Body.games : throw new SteamLibraryException($"Steam returned an error: {response.Result}.");
    }

    private async Task<WebSignIn?> SignInToWeb(SteamClient client, SteamID steamId, string refreshToken, CancellationToken cancellation = default)
    {
        try
        {
            AccessTokenGenerateResult token = await client.Authentication.GenerateAccessTokenForAppAsync(steamId, refreshToken, false).WaitAsync(cancellation);
            return string.IsNullOrEmpty(token.AccessToken) ? null : new() { SteamId = steamId.ConvertToUInt64(), AccessToken = token.AccessToken };
        }
        catch (Exception) when (!cancellation.IsCancellationRequested)
        {
            // Only the store lists need this, so the owned games are still worth returning.
            return null;
        }
    }

    private void Disconnect(SteamClient client)
    {
        try
        {
            client.Disconnect();
        }
        catch (InvalidOperationException)
        {
            // SteamKit can throw this when Steam has already closed the socket, as it does after refusing a logon.
            // The connection is gone either way, and letting it escape would replace the outcome of the load.
        }
    }

    private async Task Pump(CallbackManager callbacks, CancellationToken cancellation = default)
    {
        // ForceYielding moves the loop off the caller's (UI) context.
        await Task.CompletedTask.ConfigureAwait(ConfigureAwaitOptions.ForceYielding);
        while (!cancellation.IsCancellationRequested)
        {
            await callbacks.RunWaitCallbackAsync(cancellation).ConfigureAwait(false);
        }
    }
}
