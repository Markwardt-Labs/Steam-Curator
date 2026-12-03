namespace Markwardt.SteamCurator;

/// <summary>Reads and changes the signed in account's lists on the store.</summary>
internal interface ISteamAccount
{
    /// <summary>Reads the wishlist and the ignored games.</summary>
    /// <param name="web">The web sign in.</param>
    /// <param name="cancellation">Abandons the request.</param>
    /// <returns>The lists.</returns>
    /// <exception cref="SteamStoreException">The store could not be read or did not accept the sign in.</exception>
    Task<AccountLists> GetLists(WebSignIn web, CancellationToken cancellation = default);

    /// <summary>Adds a game to the wishlist or removes it.</summary>
    /// <param name="web">The web sign in.</param>
    /// <param name="appId">The game.</param>
    /// <param name="isWishlisted">Whether it should be on the wishlist.</param>
    /// <param name="cancellation">Abandons the request.</param>
    /// <returns>A task that completes when the store has accepted the change.</returns>
    /// <exception cref="SteamStoreException">The change was not made, or could not be confirmed.</exception>
    Task SetWishlisted(WebSignIn web, uint appId, bool isWishlisted, CancellationToken cancellation = default);

    /// <summary>Ignores a game or stops ignoring it.</summary>
    /// <param name="web">The web sign in.</param>
    /// <param name="appId">The game.</param>
    /// <param name="isIgnored">Whether it should be ignored.</param>
    /// <param name="cancellation">Abandons the request.</param>
    /// <returns>A task that completes when the store has accepted the change.</returns>
    /// <exception cref="SteamStoreException">The change was not made, or could not be confirmed.</exception>
    Task SetIgnored(WebSignIn web, uint appId, bool isIgnored, CancellationToken cancellation = default);
}

/// <summary>Uses the requests the store's own pages make. Steam does not document them.</summary>
/// <param name="http">Sends the requests. It must neither keep cookies nor follow redirects.</param>
internal sealed class SteamAccount(HttpClient http) : ISteamAccount
{
    private readonly string root = "https://store.steampowered.com/";

    // The store only checks that this cookie and the form field of the same name agree.
    private readonly string sessionId = Convert.ToHexStringLower(RandomNumberGenerator.GetBytes(12));

    /// <inheritdoc />
    public async Task<AccountLists> GetLists(WebSignIn web, CancellationToken cancellation = default)
    {
        // The time keeps a cached answer from hiding a change just made.
        using HttpRequestMessage request = new(HttpMethod.Get, $"{root}dynamicstore/userdata/?t={DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()}");
        string body = await Send(web, request, cancellation);
        try
        {
            using JsonDocument document = JsonDocument.Parse(body);
            JsonElement data = document.RootElement;

            // A request that is not signed in succeeds with every list empty. Any signed in account owns some package,
            // so this is what tells an empty wishlist apart from a sign in the store did not accept.
            if (Ids(data, "rgOwnedPackages").Count == 0)
            {
                throw new SteamStoreException("The Steam store did not accept the web sign in. Press F5 to try again.");
            }

            return new() { Wishlist = Ids(data, "rgWishlist"), Ignored = Ids(data, "rgIgnoredApps") };
        }
        catch (Exception exception) when (exception is JsonException or InvalidOperationException or FormatException or KeyNotFoundException)
        {
            throw new SteamStoreException("The Steam store sent an unexpected response.", exception);
        }
    }

    /// <inheritdoc />
    public Task SetWishlisted(WebSignIn web, uint appId, bool isWishlisted, CancellationToken cancellation = default)
        => Change(web, isWishlisted ? "api/addtowishlist" : "api/removefromwishlist", appId, [], cancellation);

    /// <inheritdoc />
    public Task SetIgnored(WebSignIn web, uint appId, bool isIgnored, CancellationToken cancellation = default)
        => Change(web, "recommended/ignorerecommendation/", appId, isIgnored ? [new("ignore_reason", "0")] : [new("remove", "1")], cancellation);

    private async Task Change(WebSignIn web, string path, uint appId, IEnumerable<KeyValuePair<string, string>> extra, CancellationToken cancellation = default)
    {
        using HttpRequestMessage request = new(HttpMethod.Post, root + path)
        {
            Content = new FormUrlEncodedContent(
            [
                new("sessionid", sessionId),
                new("appid", appId.ToString(CultureInfo.InvariantCulture)),
                .. extra
            ])
        };
        request.Headers.Referrer = new(root);
        request.Headers.Add("Origin", root.TrimEnd('/'));

        if (!IsAccepted(await Send(web, request, cancellation)))
        {
            throw new SteamStoreException("Steam did not accept the change. Press F5 to refresh, then try again.");
        }
    }

    // Accepts the two shapes the store answers with, "true" and an object whose "success" is true or 1.
    private bool IsAccepted(string body)
    {
        try
        {
            using JsonDocument document = JsonDocument.Parse(body);
            JsonElement result = document.RootElement;
            if (result.ValueKind == JsonValueKind.Object && !result.TryGetProperty("success", out result))
            {
                return false;
            }

            return result.ValueKind == JsonValueKind.True || (result.ValueKind == JsonValueKind.Number && result.TryGetInt32(out int code) && code == 1);
        }
        catch (JsonException)
        {
            return false;
        }
    }

    private async Task<string> Send(WebSignIn web, HttpRequestMessage request, CancellationToken cancellation = default)
    {
        request.Headers.Add("Cookie", $"steamLoginSecure={web.SteamId}%7C%7C{web.AccessToken}; sessionid={sessionId}");
        try
        {
            using HttpResponseMessage response = await http.SendAsync(request, cancellation);
            if (response.StatusCode == HttpStatusCode.TooManyRequests)
            {
                throw new SteamStoreException("Steam is limiting requests. Wait a minute and try again.");
            }

            // A redirect leads to the sign in page.
            if (!response.IsSuccessStatusCode)
            {
                throw new SteamStoreException($"The Steam store refused the request ({(int)response.StatusCode}). Press F5 to refresh, then try again.");
            }

            return await response.Content.ReadAsStringAsync(cancellation);
        }
        catch (HttpRequestException exception)
        {
            throw new SteamStoreException("Could not reach the Steam store. Check your network and try again.", exception);
        }
        catch (OperationCanceledException exception) when (!cancellation.IsCancellationRequested)
        {
            throw new SteamStoreException("The Steam store did not respond in time. Try again.", exception);
        }
    }

    // The store sends an empty list as an array, but a filled map of ignored games as an object keyed by id.
    private IReadOnlyList<uint> Ids(JsonElement data, string property)
    {
        if (!data.TryGetProperty(property, out JsonElement value))
        {
            throw new SteamStoreException("The Steam store sent an unexpected response.");
        }

        return value.ValueKind == JsonValueKind.Object
            ? value.EnumerateObject().Select(entry => uint.Parse(entry.Name, CultureInfo.InvariantCulture)).ToList()
            : value.EnumerateArray().Select(entry => entry.GetUInt32()).ToList();
    }
}
