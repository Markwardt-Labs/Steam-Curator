namespace Markwardt.SteamCurator.Tests;

public sealed class SteamAccountTests
{
    private readonly WebSignIn web = new() { SteamId = 7, AccessToken = "secret-token" };

    [Fact]
    public async Task ReadsBothListsUsingTheSignInCookie()
    {
        SteamAccount account = Create("""{"rgOwnedPackages":[1],"rgWishlist":[10,20],"rgIgnoredApps":{"30":0,"40":0}}""", out FakeHttp http);

        AccountLists lists = await account.GetLists(web, TestContext.Current.CancellationToken);

        Assert.Equal([10u, 20u], lists.Wishlist);
        Assert.Equal([30u, 40u], lists.Ignored);
        (HttpMethod Method, string Url, string Body, string Cookie) request = Assert.Single(http.Requests);
        Assert.StartsWith("steamLoginSecure=7%7C%7Csecret-token; sessionid=", request.Cookie);
        Assert.DoesNotContain("secret-token", request.Url);
    }

    [Fact]
    public async Task AnEmptyIgnoreListArrivesAsAnArray()
    {
        SteamAccount account = Create("""{"rgOwnedPackages":[1],"rgWishlist":[],"rgIgnoredApps":[]}""", out _);

        Assert.Empty((await account.GetLists(web, TestContext.Current.CancellationToken)).Ignored);
    }

    [Theory]
    [InlineData("""{"rgOwnedPackages":[],"rgWishlist":[],"rgIgnoredApps":[]}""")]
    [InlineData("""{}""")]
    [InlineData("<html>")]
    public async Task AnAnswerThatIsNotSignedInIsNotTakenForEmptyLists(string body)
    {
        SteamAccount account = Create(body, out _);

        await Assert.ThrowsAsync<SteamStoreException>(() => account.GetLists(web, TestContext.Current.CancellationToken));
    }

    [Theory]
    [InlineData(true, false, "api/addtowishlist", "appid=10")]
    [InlineData(false, false, "api/removefromwishlist", "appid=10")]
    [InlineData(true, true, "recommended/ignorerecommendation/", "ignore_reason=0")]
    [InlineData(false, true, "recommended/ignorerecommendation/", "remove=1")]
    public async Task ChangesPostTheGameWithAMatchingSessionId(bool value, bool isIgnore, string path, string field)
    {
        SteamAccount account = Create("""{"success":true}""", out FakeHttp http);

        await (isIgnore
            ? account.SetIgnored(web, 10, value, TestContext.Current.CancellationToken)
            : account.SetWishlisted(web, 10, value, TestContext.Current.CancellationToken));

        (HttpMethod Method, string Url, string Body, string Cookie) request = Assert.Single(http.Requests);
        Assert.Equal(HttpMethod.Post, request.Method);
        Assert.Equal("https://store.steampowered.com/" + path, request.Url);
        Assert.Contains(field, request.Body);
        string sessionId = request.Body.Split('&')[0].Split('=')[1];
        Assert.EndsWith("sessionid=" + sessionId, request.Cookie);
    }

    [Theory]
    [InlineData(HttpStatusCode.OK, """{"success":false}""")]
    [InlineData(HttpStatusCode.OK, "<html>")]
    [InlineData(HttpStatusCode.OK, "[]")]
    [InlineData(HttpStatusCode.Redirect, "")]
    [InlineData(HttpStatusCode.TooManyRequests, "")]
    public async Task AChangeSteamDoesNotAcceptFails(HttpStatusCode status, string body)
    {
        SteamAccount account = new(new HttpClient(new FakeHttp(_ => (status, body))));

        SteamStoreException exception = await Assert.ThrowsAsync<SteamStoreException>(() => account.SetWishlisted(web, 10, true, TestContext.Current.CancellationToken));

        Assert.DoesNotContain("secret-token", exception.ToString());
    }

    [Fact]
    public void TheSignInDoesNotPrintItsToken()
        => Assert.DoesNotContain("secret-token", web.ToString());

    private SteamAccount Create(string body, out FakeHttp http)
    {
        http = new(_ => (HttpStatusCode.OK, body));
        return new(new HttpClient(http));
    }
}
