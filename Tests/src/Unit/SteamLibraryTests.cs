namespace Markwardt.SteamCurator.Tests;

public sealed class SteamLibraryTests
{
    [Fact]
    public void ConvertSortsByNameAndMapsFields()
    {
        CPlayer_GetOwnedGames_Response.Game[] source =
        [
            new() { appid = 2, name = "zeta" },
            new() { appid = 1, name = "Alpha", playtime_forever = 90, rtime_last_played = 86400 }
        ];

        IReadOnlyList<OwnedGame> games = new SteamLibrary().Convert(source);

        Assert.Equal(["Alpha", "zeta"], games.Select(x => x.Name));
        Assert.Equal(1u, games[0].AppId);
        Assert.Equal(TimeSpan.FromMinutes(90), games[0].Playtime);
        Assert.Equal(DateTimeOffset.UnixEpoch.AddDays(1), games[0].LastPlayed);
        Assert.Null(games[1].LastPlayed);
    }

    [Fact]
    public void ConvertNamesUnnamedGamesByAppId()
        => Assert.Equal("App 7", new SteamLibrary().Convert([new() { appid = 7 }])[0].Name);

    [Fact]
    public async Task SignInDoesNothingWhenAlreadyCanceled()
        => await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => new SteamLibrary().SignIn("user", "password", Mock.Of<IAuthenticator>(), cancellation: new CancellationToken(true)));

    [Fact]
    public async Task ResumeDoesNothingWhenAlreadyCanceled()
        => await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => new SteamLibrary().Resume(new() { AccountName = "user", RefreshToken = "token" }, cancellation: new CancellationToken(true)));

    [Theory]
    [InlineData(EResult.InvalidPassword, true)]
    [InlineData(EResult.Expired, true)]
    [InlineData(EResult.AccessDenied, true)]
    [InlineData(EResult.Revoked, true)]
    [InlineData(EResult.InvalidSignature, true)]
    [InlineData(EResult.ServiceUnavailable, false)]
    [InlineData(EResult.RateLimitExceeded, false)]
    [InlineData(EResult.TryAnotherCM, false)]
    public void OnlyLastingRefusalsRejectASession(EResult result, bool expected)
        => Assert.Equal(expected, SteamLibraryException.FromSessionResult(result).IsSessionRejected);

    [Theory]
    [InlineData(EResult.InvalidPassword, "Incorrect account name or password.")]
    [InlineData(EResult.RateLimitExceeded, "Too many sign in attempts. Wait a while before trying again.")]
    [InlineData(EResult.TwoFactorCodeMismatch, "The Steam Guard code was not accepted.")]
    [InlineData(EResult.Expired, "The sign in request expired or was denied. Try again.")]
    [InlineData(EResult.AccessDenied, "Steam denied the sign in.")]
    [InlineData(EResult.ServiceUnavailable, "Steam is unavailable right now. Try again.")]
    [InlineData(EResult.Busy, "Steam returned an error: Busy.")]
    public void FromResultDescribesTheFailure(EResult result, string expected)
        => Assert.Equal(expected, SteamLibraryException.FromResult(result).Message);
}
