namespace Markwardt.SteamCurator;

/// <summary>Reads the games owned by a Steam account.</summary>
internal interface ISteamLibrary
{
    /// <summary>Signs in to Steam, reads the owned games and signs out again.</summary>
    /// <param name="username">The account name.</param>
    /// <param name="password">The account password. It is never stored.</param>
    /// <param name="authenticator">Answers Steam Guard challenges.</param>
    /// <param name="progress">Receives a description of each stage.</param>
    /// <param name="cancellation">Abandons the sign in.</param>
    /// <returns>The owned games, sorted by name.</returns>
    /// <exception cref="SteamLibraryException">Steam could not be reached or refused a request.</exception>
    /// <exception cref="OperationCanceledException">The sign in was canceled.</exception>
    Task<IReadOnlyList<OwnedGame>> GetOwnedGames(string username, string password, IAuthenticator authenticator, IProgress<string>? progress = null, CancellationToken cancellation = default);
}

/// <inheritdoc />
internal sealed class SteamLibrary : ISteamLibrary
{
    private readonly TimeSpan timeout = TimeSpan.FromSeconds(30);
    private readonly int connectionAttempts = 3;

    /// <inheritdoc />
    public async Task<IReadOnlyList<OwnedGame>> GetOwnedGames(string username, string password, IAuthenticator authenticator, IProgress<string>? progress = null, CancellationToken cancellation = default)
    {
        cancellation.ThrowIfCancellationRequested();

        SteamClient client = new();
        CallbackManager callbacks = new(client);
        SteamUser user = client.GetHandler<SteamUser>()!;
        SteamUnifiedMessages messages = client.GetHandler<SteamUnifiedMessages>()!;

        // True once the current attempt connects, false if it is dropped first.
        TaskCompletionSource<bool> connection = new(TaskCreationOptions.RunContinuationsAsynchronously);
        TaskCompletionSource<SteamUser.LoggedOnCallback> loggedOn = new(TaskCreationOptions.RunContinuationsAsynchronously);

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
            CredentialsAuthSession authSession = await client.Authentication.BeginAuthSessionViaCredentialsAsync(new AuthSessionDetails
            {
                Username = username,
                Password = password,
                Authenticator = authenticator,
                DeviceFriendlyName = "Steam Curator",
                IsPersistentSession = false
            }).WaitAsync(session.Token);

            // The authenticator's prompts take no token, so the outer wait is what abandons a pending prompt.
            AuthPollResult auth = await authSession.PollingWaitForResultAsync(session.Token).WaitAsync(session.Token);

            user.LogOn(new SteamUser.LogOnDetails
            {
                Username = auth.AccountName,
                AccessToken = auth.RefreshToken,

                // A distinct id keeps this logon from replacing a Steam client running on the same machine.
                LoginID = (uint)Random.Shared.Next(1, int.MaxValue)
            });

            SteamUser.LoggedOnCallback logon = await loggedOn.Task.WaitAsync(timeout, session.Token);
            if (logon.Result != EResult.OK)
            {
                throw SteamLibraryException.FromResult(logon.Result);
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

            user.LogOff();
            return Convert(response.Body.games);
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
            client.Disconnect();
            await pumping.CancelAsync();
            await pump.ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
        }
    }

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
