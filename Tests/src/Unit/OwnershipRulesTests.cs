namespace Markwardt.SteamCurator.Tests;

public sealed class OwnershipRulesTests
{
    private readonly OwnershipRules rules = new();

    [Fact]
    public void HoldsOnlyTheAccountsOwnLicensesThatAreInForce()
    {
        PackageLicense[] licenses =
        [
            License(1),
            License(2, flags: ELicenseFlags.Renew | ELicenseFlags.RegionRestrictionExpired),
            License(3, owner: 99),
            License(4, flags: ELicenseFlags.Expired),
            License(5, flags: ELicenseFlags.CancelledByAdmin),
            License(6, flags: ELicenseFlags.Borrowed),
            License(0),
            License(1)
        ];

        Assert.Equal([1u, 2u], rules.Held(licenses, 7).Select(x => x.PackageId));
    }

    [Fact]
    public void ReadsTheApplicationsOfAPackage()
        => Assert.Equal([523650u, 10u], rules.AppIds(Package(("appids", [("0", "523650"), ("1", "10")]))));

    [Fact]
    public void AFreeWeekendOwnsNothing()
        => Assert.Empty(rules.AppIds(Package(("appids", [("0", "523650")]), ("extended", [("freeweekend", "1")]))));

    [Theory]
    [InlineData("Game", "False Myth")]
    [InlineData("game", "False Myth")]
    [InlineData("DLC", null)]
    [InlineData("Demo", null)]
    [InlineData("Tool", null)]
    [InlineData(null, null)]
    public void OnlyGamesAreNamed(string? type, string? expected)
    {
        KeyValue common = new("common");
        common.Children.Add(new("name", "False Myth"));
        if (type is not null)
        {
            common.Children.Add(new("type", type));
        }

        KeyValue app = new("appinfo");
        app.Children.Add(common);

        Assert.Equal(expected, rules.GameName(app));
    }

    [Fact]
    public void AnApplicationThatDoesNotDescribeItselfIsNotAGame()
        => Assert.Null(rules.GameName(new("appinfo")));

    [Fact]
    public void AddsTheMissingGamesWithTheirPlaytime()
    {
        OwnedGame[] reported = [new() { AppId = 2, Name = "Beta", Playtime = TimeSpan.FromMinutes(5) }];
        Dictionary<uint, string> missing = new() { [2] = "Renamed", [3] = "Gamma", [1] = "alpha" };

        IReadOnlyList<OwnedGame> games = rules.Merge(reported, missing, new Dictionary<uint, string>(), [new() { appid = 1, playtime_forever = 90, last_playtime = 86400 }]);

        Assert.Equal(["alpha", "Beta", "Gamma"], games.Select(x => x.Name));
        Assert.Equal(TimeSpan.FromMinutes(90), games[0].Playtime);
        Assert.Equal(DateTimeOffset.UnixEpoch.AddDays(1), games[0].LastPlayed);
        Assert.Equal(TimeSpan.FromMinutes(5), games[1].Playtime);
        Assert.Equal(TimeSpan.Zero, games[2].Playtime);
        Assert.Null(games[2].LastPlayed);
    }

    [Fact]
    public void OnlySharedGamesThatCanBePlayedCount()
    {
        IReadOnlyDictionary<uint, string> shared = rules.Shared(
        [
            App(1, "Playable"),
            App(2, "Excluded", reason: ESharedLibraryExcludeReason.k_ESharedLibrary_LicensePrivate),
            App(3, "Soundtrack", type: EProtoAppType.k_EAppTypeMusicAlbum),
            App(4, ""),
            App(1, "Playable twice")
        ]);

        Assert.Equal(new Dictionary<uint, string> { [1] = "Playable", [4] = "App 4" }, shared);
    }

    [Fact]
    public void SharedGamesAreMarkedUnlessAlsoOwned()
    {
        OwnedGame[] reported = [new() { AppId = 1, Name = "Reported" }];
        Dictionary<uint, string> licensed = new() { [2] = "Licensed" };
        Dictionary<uint, string> shared = new() { [1] = "Reported", [2] = "Licensed", [3] = "Shared" };

        IReadOnlyList<OwnedGame> games = rules.Merge(reported, licensed, shared, [new() { appid = 3, playtime_forever = 30 }]);

        Assert.Equal([("Licensed", false), ("Reported", false), ("Shared", true)], games.Select(x => (x.Name, x.IsShared)));
        Assert.Equal(TimeSpan.FromMinutes(30), games[2].Playtime);
    }

    private CFamilyGroups_GetSharedLibraryApps_Response.SharedApp App(
        uint appId,
        string name,
        ESharedLibraryExcludeReason reason = ESharedLibraryExcludeReason.k_ESharedLibrary_Included,
        EProtoAppType type = EProtoAppType.k_EAppTypeGame)
        => new() { appid = appId, name = name, exclude_reason = reason, app_type = type };

    private PackageLicense License(uint package, uint owner = 7, ELicenseFlags flags = ELicenseFlags.None)
        => new() { PackageId = package, OwnerAccountId = owner, Flags = flags };

    private KeyValue Package(params (string Name, (string Name, string Value)[] Children)[] sections)
    {
        KeyValue package = new("1");
        foreach ((string name, (string Name, string Value)[] children) in sections)
        {
            KeyValue section = new(name);
            section.Children.AddRange(children.Select(x => new KeyValue(x.Name, x.Value)));
            package.Children.Add(section);
        }

        return package;
    }
}
