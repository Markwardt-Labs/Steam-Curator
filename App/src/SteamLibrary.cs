namespace Markwardt.SteamCurator;

/// <summary>Reads the games a Steam account owns or has shared with it.</summary>
internal interface ISteamLibrary
{
    /// <summary>Signs in to Steam with a password, reads the owned and shared games and disconnects.</summary>
    /// <param name="username">The account name.</param>
    /// <param name="password">The account password. It is never stored.</param>
    /// <param name="authenticator">Answers Steam Guard challenges.</param>
    /// <param name="progress">Receives a description of each stage.</param>
    /// <param name="cancellation">Abandons the sign in.</param>
    /// <returns>The games, the web sign in and the session that can sign in again.</returns>
    /// <exception cref="SteamLibraryException">Steam could not be reached or refused a request.</exception>
    /// <exception cref="OperationCanceledException">The sign in was canceled.</exception>
    Task<SteamSignIn> SignIn(string username, string password, IAuthenticator authenticator, IProgress<string>? progress = null, CancellationToken cancellation = default);

    /// <summary>Signs in to Steam with a saved session, reads the owned and shared games and disconnects.</summary>
    /// <param name="session">The session from an earlier sign in.</param>
    /// <param name="progress">Receives a description of each stage.</param>
    /// <param name="cancellation">Abandons the sign in.</param>
    /// <returns>The games and the web sign in.</returns>
    /// <exception cref="SteamLibraryException">
    /// Steam could not be reached or refused a request. <see cref="SteamLibraryException.IsSessionRejected"/> tells
    /// whether the session is no longer usable.
    /// </exception>
    /// <exception cref="OperationCanceledException">The sign in was canceled.</exception>
    Task<SteamSignIn> Resume(SteamSession session, IProgress<string>? progress = null, CancellationToken cancellation = default);
}

/// <inheritdoc />
internal sealed class SteamLibrary : ISteamLibrary
{
    private readonly TimeSpan timeout = TimeSpan.FromSeconds(30);
    private readonly int connectionAttempts = 5;
    private readonly IOwnershipRules ownership = new OwnershipRules();
    private readonly ILicensedGames licensedGames = new LicensedGames(new OwnershipRules());
    private readonly ISharedGames sharedGames = new SharedGames(new OwnershipRules());

    /// <inheritdoc />
    public Task<SteamSignIn> SignIn(string username, string password, IAuthenticator authenticator, IProgress<string>? progress = null, CancellationToken cancellation = default)
        => Load(
            async (client, abandon) =>
            {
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
            false,
            progress,
            cancellation);

    /// <inheritdoc />
    public Task<SteamSignIn> Resume(SteamSession session, IProgress<string>? progress = null, CancellationToken cancellation = default)
        => Load((_, _) => Task.FromResult(session), true, progress, cancellation);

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

    private async Task<SteamSignIn> Load(
        Func<SteamClient, CancellationToken, Task<SteamSession>> authorize,
        bool isResume,
        IProgress<string>? progress,
        CancellationToken cancellation = default)
    {
        cancellation.ThrowIfCancellationRequested();

        // WebSocket only: the TCP servers SteamKit otherwise falls back to often accept a connection and then stall.
        SteamClient client = new(SteamConfiguration.Create(builder => builder.WithProtocolTypes(ProtocolTypes.WebSocket)));
        CallbackManager callbacks = new(client);
        SteamUser user = client.GetHandler<SteamUser>()!;
        SteamUnifiedMessages messages = client.GetHandler<SteamUnifiedMessages>()!;
        SteamApps apps = client.GetHandler<SteamApps>()!;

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

            progress?.Report("Signing in...");
            SteamSession saved = await authorize(client, session.Token);
            user.LogOn(new SteamUser.LogOnDetails
            {
                Username = saved.AccountName,
                AccessToken = saved.RefreshToken,
                ShouldRememberPassword = true,

                // A distinct id keeps this logon from replacing a Steam client running on the same machine.
                LoginID = (uint)Random.Shared.Next(1, int.MaxValue)
            });

            SteamUser.LoggedOnCallback logon;
            try
            {
                logon = await loggedOn.Task.WaitAsync(timeout, session.Token);
            }
            catch (OperationCanceledException) when (loggedOn.Task.IsCompletedSuccessfully)
            {
                // Steam drops the connection right after refusing a logon, and the refusal says more than the drop.
                logon = await loggedOn.Task;
            }

            if (logon.Result != EResult.OK)
            {
                throw isResume ? SteamLibraryException.FromSessionResult(logon.Result) : SteamLibraryException.FromResult(logon.Result);
            }

            progress?.Report("Loading owned games...");
            Player player = messages.CreateService<Player>();
            SteamUnifiedMessages.ServiceMethodResponse<CPlayer_GetOwnedGames_Response> response = await player.GetOwnedGames(new CPlayer_GetOwnedGames_Request
            {
                steamid = logon.ClientSteamID!.ConvertToUInt64(),
                include_appinfo = true,
                include_played_free_games = true,
                skip_unvetted_apps = false,
                language = "english"
            }).ToTask().WaitAsync(session.Token);

            if (response.Result != EResult.OK)
            {
                throw SteamLibraryException.FromResult(response.Result);
            }

            progress?.Report("Checking your licenses and shared games...");
            (IReadOnlyList<OwnedGame> games, string? problem) = await Complete(
                Convert(response.Body.games),
                licenses.Task,
                logon.ClientSteamID!,
                apps,
                messages,
                session.Token);

            WebSignIn? web = await SignInToWeb(client, logon.ClientSteamID!, saved.RefreshToken, session.Token);
            user.LogOff();
            return new()
            {
                Session = saved,
                Games = games,
                Problem = problem,
                Web = web,
                Country = string.IsNullOrEmpty(logon.IPCountryCode) ? "US" : logon.IPCountryCode
            };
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
            Disconnect(client);
            await pumping.CancelAsync();
            await pump.ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
        }
    }

    // Steam's list of owned games leaves some out and has none that are only shared, so both are looked up as well.
    // Each lookup that fails costs only its own games.
    private async Task<(IReadOnlyList<OwnedGame> Games, string? Problem)> Complete(
        IReadOnlyList<OwnedGame> reported,
        Task<IReadOnlyList<PackageLicense>> licenses,
        SteamID steamId,
        SteamApps apps,
        SteamUnifiedMessages messages,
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
        IReadOnlyDictionary<uint, string> shared = await Attempt(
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
            problems.Count == 0 ? null : $"{string.Join(" ", problems)} Press Refresh to try again.");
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
