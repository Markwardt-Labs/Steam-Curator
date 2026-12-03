namespace Markwardt.SteamCurator.Tests;

public sealed class SteamSessionTests
{
    [Fact]
    public void DescriptionOmitsTheToken()
        => Assert.DoesNotContain("hidden", new SteamSession { AccountName = "user", RefreshToken = "hidden" }.ToString());
}
