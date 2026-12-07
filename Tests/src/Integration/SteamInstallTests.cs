namespace Markwardt.SteamCurator.Tests;

public sealed class SteamInstallTests : IDisposable
{
    private readonly string root = Path.Combine(Path.GetTempPath(), "steam-install-" + Guid.NewGuid().ToString("N"));
    private readonly string other = Path.Combine(Path.GetTempPath(), "steam-library-" + Guid.NewGuid().ToString("N"));

    public SteamInstallTests()
    {
        Directory.CreateDirectory(Path.Combine(root, "steamapps"));
        Directory.CreateDirectory(Path.Combine(other, "steamapps", "compatdata", "30"));
        Write(Path.Combine(root, "steamapps", "libraryfolders.vdf"), $$"""
            "libraryfolders"
            {
              "0" { "path" "{{root}}" }
              "1" { "path" "{{other}}" }
            }
            """);
        Manifest(root, 10, 4, "First", 1_073_741_824);
        Manifest(root, 11, 6, "Waiting", 500);
        Manifest(root, 12, 4 | 256, "Running", 600);
        Manifest(root, 13, 4 | 512, "Paused", 700);
        Manifest(root, 14, 514, "Pending Install", 0);
        Manifest(other, 30, 4, "Second", 2048);
        Write(Path.Combine(root, "steamapps", "appmanifest_99.acf"), "not a manifest {");
        Write(Path.Combine(root, "config", "loginusers.vdf"), """
            "users"
            {
              "76561197960266728" { "AccountName" "Someone" "PersonaName" "x" }
              "76561197960266729" { "AccountName" "Else" }
            }
            """);
        Write(Path.Combine(root, "config", "config.vdf"), """
            "InstallConfigStore" { "Software" { "Valve" { "Steam" { "CompatToolMapping"
            {
              "10" { "name" "proton_9" "config" "" "priority" "250" }
              "30" { "name" "" }
              "oops" { "name" "x" }
            } } } } }
            """);
        Write(Path.Combine(root, "userdata", "1000", "config", "localconfig.vdf"), """
            "UserLocalConfigStore" { "Software" { "Valve" { "Steam" { "apps"
            {
              "10" { "LaunchOptions" "-fast %command%" }
              "12" { "LaunchOptions" "" "Playtime" "5" }
              "30" { "LaunchOptions" "-other" }
            } } } } }
            """);
        Write(Path.Combine(root, "userdata", "1001", "config", "localconfig.vdf"), """
            "UserLocalConfigStore" { "Software" { "Valve" { "Steam" { "apps" { "10" { "LaunchOptions" "-wrong" } } } } } }
            """);
    }

    [Fact]
    public async Task ReadsTheInstalledGamesOfEveryLibraryFolder()
    {
        SteamInstallation steam = await new SteamInstall([root]).Read("someone", TestContext.Current.CancellationToken);

        Assert.True(steam.IsFound);
        Assert.Equal<uint>([10, 11, 12, 13, 30], steam.Games.Keys.Order());
        InstalledGame first = steam.Games[10];
        Assert.Equal(Path.Combine(root, "steamapps", "common", "First"), first.Path);
        Assert.Equal(1_073_741_824, first.SizeOnDisk);
        Assert.Equal("1.0 GB", first.SizeText);
        Assert.Null(first.PrefixPath);
        Assert.Equal(Path.Combine(other, "steamapps", "common", "Second"), steam.Games[30].Path);
        Assert.Equal(Path.Combine(other, "steamapps", "compatdata", "30"), steam.Games[30].PrefixPath);
    }

    [Fact]
    public async Task ReadsHowEachInstalledGameStandsWithAnUpdate()
    {
        SteamInstallation steam = await new SteamInstall([root]).Read("someone", TestContext.Current.CancellationToken);

        Assert.Equal(InstallUpdate.None, steam.Games[10].Update);
        Assert.Equal(InstallUpdate.Pending, steam.Games[11].Update);
        Assert.Equal(InstallUpdate.Running, steam.Games[12].Update);
        Assert.Equal(InstallUpdate.Paused, steam.Games[13].Update);
    }

    [Fact]
    public async Task ReadsWhatTheUserSetForTheNamedAccountOnly()
    {
        SteamInstallation steam = await new SteamInstall([root]).Read("SOMEONE", TestContext.Current.CancellationToken);

        Assert.Equal(new SteamAppSettings { LaunchOptions = "-fast %command%", CompatTool = "proton_9" }, steam.Settings[10]);
        Assert.Equal(new SteamAppSettings { LaunchOptions = "-other" }, steam.Settings[30]);
        Assert.DoesNotContain(12u, steam.Settings.Keys);
        Assert.Equal<uint>([10, 30], steam.Settings.Keys.Order());
    }

    [Fact]
    public async Task ReadsNoLaunchOptionsOfAnAccountItDoesNotKnow()
    {
        SteamInstallation steam = await new SteamInstall([root]).Read("nobody", TestContext.Current.CancellationToken);

        Assert.True(steam.IsFound);
        Assert.Equal(new SteamAppSettings { CompatTool = "proton_9" }, steam.Settings[10]);
        Assert.Single(steam.Settings);
    }

    [Fact]
    public async Task UsesTheFirstPlaceSteamIsFoundIn()
    {
        string nothing = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));

        SteamInstallation steam = await new SteamInstall([nothing, root, other]).Read("someone", TestContext.Current.CancellationToken);

        Assert.Equal(Path.Combine(root, "steamapps", "common", "First"), steam.Games[10].Path);
    }

    [Fact]
    public async Task SaysSteamIsNotFoundWhereItIsNotInstalled()
    {
        SteamInstallation steam = await new SteamInstall([Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"))]).Read("someone", TestContext.Current.CancellationToken);

        Assert.False(steam.IsFound);
        Assert.Empty(steam.Games);
        Assert.Empty(steam.Settings);
        Assert.True(steam.IsSameAs(new()));
    }

    [Fact]
    public async Task ReadsAgainWhatHasChangedSinceItWasLastRead()
    {
        SteamInstall install = new([root]);
        SteamInstallation before = await install.Read("someone", TestContext.Current.CancellationToken);
        Manifest(root, 10, 4 | 2, "First", 4096);
        string localConfig = Path.Combine(root, "userdata", "1000", "config", "localconfig.vdf");
        Write(localConfig, """
            "UserLocalConfigStore" { "Software" { "Valve" { "Steam" { "apps" { "10" { "LaunchOptions" "-changed" } } } } } }
            """);

        SteamInstallation after = await install.Read("someone", TestContext.Current.CancellationToken);
        SteamInstallation again = await install.Read("someone", TestContext.Current.CancellationToken);

        Assert.False(before.IsSameAs(after));
        Assert.Equal(InstallUpdate.Pending, after.Games[10].Update);
        Assert.Equal(4096, after.Games[10].SizeOnDisk);
        Assert.Equal("-changed", after.Settings[10].LaunchOptions);
        Assert.True(after.IsSameAs(again));
    }

    [Fact]
    public async Task ChangesNothingInSteamsFiles()
    {
        string[] files = Directory.EnumerateFiles(root, "*", SearchOption.AllDirectories).Concat(Directory.EnumerateFiles(other, "*", SearchOption.AllDirectories)).Order().ToArray();
        string[] before = files.Select(x => File.GetLastWriteTimeUtc(x).Ticks + ":" + new FileInfo(x).Length).ToArray();

        await new SteamInstall([root]).Read("someone", TestContext.Current.CancellationToken);

        Assert.Equal(before, files.Select(x => File.GetLastWriteTimeUtc(x).Ticks + ":" + new FileInfo(x).Length));
    }

    [Fact]
    public async Task StopsWhenAbandoned()
    {
        using CancellationTokenSource cancellation = new();
        await cancellation.CancelAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => new SteamInstall([root]).Read("someone", cancellation.Token));
    }

    public void Dispose()
    {
        Directory.Delete(root, true);
        Directory.Delete(other, true);
    }

    private void Manifest(string library, uint appId, uint flags, string directory, long size)
        => Write(Path.Combine(library, "steamapps", $"appmanifest_{appId}.acf"), $$"""
            "AppState"
            {
              "appid" "{{appId}}"
              "StateFlags" "{{flags}}"
              "installdir" "{{directory}}"
              "SizeOnDisk" "{{size}}"
            }
            """);

    private void Write(string path, string content)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, content);
    }
}
