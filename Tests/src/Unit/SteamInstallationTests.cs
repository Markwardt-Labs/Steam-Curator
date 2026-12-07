namespace Markwardt.SteamCurator.Tests;

public sealed class SteamInstallationTests
{
    [Fact]
    public void ReadingsAreTheSameWhenNothingDiffers()
    {
        SteamInstallation first = Reading(100);
        SteamInstallation second = Reading(100);

        Assert.True(first.IsSameAs(second));
        Assert.True(new SteamInstallation().IsSameAs(new()));
    }

    [Fact]
    public void ReadingsDifferByWhatIsInstalledOrSet()
    {
        SteamInstallation reading = Reading(100);

        Assert.False(reading.IsSameAs(Reading(200)));
        Assert.False(reading.IsSameAs(new() { IsFound = true }));
        Assert.False(reading.IsSameAs(reading with { Settings = new Dictionary<uint, SteamAppSettings> { [1] = new() { LaunchOptions = "-other" } } }));
        Assert.False(reading.IsSameAs(reading with { IsFound = false }));
    }

    private SteamInstallation Reading(long size)
        => new()
        {
            IsFound = true,
            Games = new Dictionary<uint, InstalledGame> { [1] = new() { AppId = 1, Path = "/games/one", SizeOnDisk = size } },
            Settings = new Dictionary<uint, SteamAppSettings> { [1] = new() { LaunchOptions = "-fast" } }
        };
}
