namespace Markwardt.SteamCurator.Tests;

public sealed class InstalledGameTests
{
    [Theory]
    [InlineData(0, "")]
    [InlineData(-5, "")]
    [InlineData(512, "512 B")]
    [InlineData(2048, "2.0 KB")]
    [InlineData(150 * 1024, "150 KB")]
    [InlineData(850L * 1024 * 1024, "850 MB")]
    [InlineData(9_600_000_000, "8.9 GB")]
    [InlineData(40L * 1024 * 1024 * 1024, "40 GB")]
    [InlineData(3L * 1024 * 1024 * 1024 * 1024, "3.0 TB")]
    [InlineData(5000L * 1024 * 1024 * 1024 * 1024, "5000 TB")]
    public void SizesAreWordedInTheLargestFittingUnit(long bytes, string expected)
        => Assert.Equal(expected, Game(bytes).SizeText);

    [Theory]
    [InlineData("None", "Installed, 12 GB")]
    [InlineData("Pending", "Installed, 12 GB, update waiting")]
    [InlineData("Running", "Installed, 12 GB, updating")]
    [InlineData("Paused", "Installed, 12 GB, update paused")]
    public void DescribesTheInstallationAndAnyUpdate(string update, string expected)
        => Assert.Equal(expected, (Game(12L * 1024 * 1024 * 1024) with { Update = Enum.Parse<InstallUpdate>(update) }).Description);

    [Fact]
    public void DescribesAnInstallationWhoseSizeIsNotCounted()
    {
        Assert.Equal("Installed", Game(0).Description);
        Assert.Equal("Installed, update waiting", (Game(0) with { Update = InstallUpdate.Pending }).Description);
    }

    private InstalledGame Game(long bytes)
        => new() { AppId = 1, Path = "/games/one", SizeOnDisk = bytes };
}
