namespace Markwardt.SteamCurator.Tests;

public sealed class SteamClientTests
{
    private readonly TestLibrary test = new();
    private readonly string folder = Path.Combine(Path.GetTempPath(), "steam-client-tests");

    public SteamClientTests()
    {
        test.Add(1, "Alpha", 70);
        test.Add(2, "Beta", 80);
        test.Add(3, "Gamma", 90);
        test.Add(4, "Delta", 60);
        test.Wishlist.Add(4);
    }

    [Fact]
    public async Task GamesAreNotInstalledWhereSteamIsNotFound()
    {
        LibraryViewModel library = await Open();

        IGameEntry entry = Entry(library, "Alpha");

        Assert.False(entry.CanUseSteam);
        Assert.False(entry.IsInstalled);
        Assert.False(entry.CanLaunch);
        Assert.False(entry.CanManageInstall);
        Assert.False(entry.LaunchCommand.CanExecute(null));
        Assert.False(entry.SteamCommand.CanExecute(SteamAction.Verify));
        Assert.Equal(string.Empty, entry.SizeText);
    }

    [Fact]
    public async Task InstalledGamesCarryWhatSteamSaysOfThem()
    {
        UseSteam(Game(1, 3L * 1024 * 1024 * 1024, "/prefix/1"));
        test.Steam = test.Steam with { Settings = new Dictionary<uint, SteamAppSettings> { [1] = new() { LaunchOptions = "-fast", CompatTool = "proton_9" } } };
        LibraryViewModel library = await Open();

        IGameEntry installed = Entry(library, "Alpha");
        IGameEntry other = Entry(library, "Beta");

        Assert.True(installed.IsInstalled);
        Assert.Equal("3.0 GB", installed.SizeText);
        Assert.Equal("Installed, 3.0 GB", installed.InstallText);
        Assert.Equal("Play", installed.LaunchText);
        Assert.True(installed.HasPrefix);
        Assert.True(installed.CanManageInstall);
        Assert.Equal("-fast", installed.LaunchOptionsText);
        Assert.Equal("proton_9", installed.CompatToolText);
        Assert.True(installed.Ownership.HasFlag(GameOwnership.Installed));
        Assert.False(other.IsInstalled);
        Assert.Equal("Install", other.LaunchText);
        Assert.True(other.CanLaunch);
        Assert.False(other.CanManageInstall);
        Assert.False(other.HasPrefix);
        Assert.False(other.Ownership.HasFlag(GameOwnership.Installed));
    }

    [Fact]
    public async Task OnlyOwnedGamesCanBeInstalled()
    {
        UseSteam();
        LibraryViewModel library = await Open();

        Assert.True(Entry(library, "Alpha").CanLaunch);
        Assert.False(Entry(library, "Delta").CanLaunch);
    }

    [Fact]
    public async Task PlayingAnInstalledGameAsksSteamToRunIt()
    {
        UseSteam(Game(1, 100));
        LibraryViewModel library = await Open();

        await Entry(library, "Alpha").LaunchCommand.ExecuteAsync(null);

        test.Links.Verify(x => x.Run(SteamAction.Play, 1), Times.Once);
    }

    [Fact]
    public async Task AGameThatIsNotInstalledIsInstalledInstead()
    {
        UseSteam();
        LibraryViewModel library = await Open();

        await Entry(library, "Beta").LaunchCommand.ExecuteAsync(null);

        test.Links.Verify(x => x.Run(SteamAction.Install, 2), Times.Once);
    }

    [Theory]
    [InlineData("Uninstall")]
    [InlineData("Verify")]
    [InlineData("ShowInLibrary")]
    [InlineData("ShowStore")]
    [InlineData("ShowCommunity")]
    [InlineData("ShowProperties")]
    public async Task EachSteamActionIsHandedOverForTheGame(string name)
    {
        SteamAction action = Enum.Parse<SteamAction>(name);
        UseSteam(Game(1, 100));
        LibraryViewModel library = await Open();

        await Entry(library, "Alpha").SteamCommand.ExecuteAsync(action);

        test.Links.Verify(x => x.Run(action, 1), Times.Once);
    }

    [Fact]
    public async Task TheInstallFolderAndTheProtonPrefixAreOpenedAsFolders()
    {
        UseSteam(Game(1, 100, "/prefix/1"));
        LibraryViewModel library = await Open();
        IGameEntry entry = Entry(library, "Alpha");

        await entry.SteamCommand.ExecuteAsync(SteamAction.OpenFolder);
        await entry.SteamCommand.ExecuteAsync(SteamAction.OpenPrefix);

        test.Links.Verify(x => x.OpenFolder(Path.Combine(folder, "1")), Times.Once);
        test.Links.Verify(x => x.OpenFolder("/prefix/1"), Times.Once);
        test.Links.Verify(x => x.Run(It.IsAny<SteamAction>(), It.IsAny<uint>()), Times.Never);
    }

    [Fact]
    public async Task OpeningAFolderThereIsNoneOfDoesNothing()
    {
        UseSteam(Game(1, 100));
        LibraryViewModel library = await Open();

        await Entry(library, "Alpha").SteamCommand.ExecuteAsync(SteamAction.OpenPrefix);
        await Entry(library, "Beta").SteamCommand.ExecuteAsync(SteamAction.OpenFolder);

        test.Links.Verify(x => x.OpenFolder(It.IsAny<string>()), Times.Never);
        Assert.Null(library.ErrorMessage);
    }

    [Fact]
    public async Task WhenSteamCannotBeReachedTheUserIsToldSo()
    {
        UseSteam(Game(1, 100));
        test.Links.Setup(x => x.Run(SteamAction.Play, 1)).ThrowsAsync(new SteamClientException("Is Steam installed?"));
        LibraryViewModel library = await Open();

        await Entry(library, "Alpha").LaunchCommand.ExecuteAsync(null);

        Assert.Equal("Is Steam installed?", library.ErrorMessage);
    }

    [Fact]
    public async Task AFolderThatIsGoneIsReportedToTheUser()
    {
        UseSteam(Game(1, 100));
        test.Links.Setup(x => x.OpenFolder(It.IsAny<string>())).ThrowsAsync(new SteamClientException("That folder is not there any more."));
        LibraryViewModel library = await Open();

        await Entry(library, "Alpha").SteamCommand.ExecuteAsync(SteamAction.OpenFolder);

        Assert.Equal("That folder is not there any more.", library.ErrorMessage);
    }

    [Fact]
    public async Task TheInstalledFilterListsOnlyTheInstalledGames()
    {
        UseSteam(Game(1, 100), Game(3, 200));
        LibraryViewModel library = await Open();

        library.Show(GameOwnership.Installed);

        Assert.Equal(["Alpha", "Gamma"], library.Games.Select(x => x.Name).Order());
    }

    [Fact]
    public async Task TheInstalledGamesCanBeOrderedBySize()
    {
        UseSteam(Game(1, 100), Game(2, 5000), Game(3, 900));
        LibraryViewModel library = await Open();
        library.Sort.Choices.Single(x => x.Label == "Size On Disk").ToggleCommand.Execute(null);

        Assert.Equal(["Beta", "Gamma", "Alpha"], library.Games.Take(3).Select(x => x.Name));
        Assert.Equal("Size On Disk", library.Sort.Summary);
    }

    [Fact]
    public async Task WhatSteamDoesLaterShowsUpWithoutReopeningTheLibrary()
    {
        UseSteam();
        LibraryViewModel library = await Open(TimeSpan.FromMilliseconds(20));
        IGameEntry entry = Entry(library, "Alpha");
        Assert.False(entry.IsInstalled);
        Assert.False(entry.IsReadyToPlay);

        test.Steam = Steam(Game(1, 4096));
        await Eventually(() => entry.IsInstalled);

        Assert.True(entry.IsReadyToPlay);

        Assert.Equal("4.0 KB", entry.SizeText);

        test.Steam = Steam(Game(1, 4096) with { Update = InstallUpdate.Running });
        await Eventually(() => entry.HasUpdate);

        Assert.Equal("Installed, 4.0 KB, updating", entry.InstallText);
        Assert.False(entry.IsReadyToPlay);

        test.Steam = Steam();
        await Eventually(() => !entry.IsInstalled);

        Assert.True(entry.CanUseSteam);
    }

    private async Task Eventually(Func<bool> condition)
    {
        for (int attempt = 0; attempt < 200 && !condition(); attempt++)
        {
            await Task.Delay(25, TestContext.Current.CancellationToken);
        }

        Assert.True(condition());
    }

    private void UseSteam(params InstalledGame[] games)
        => test.Steam = Steam(games);

    private SteamInstallation Steam(params InstalledGame[] games)
        => new() { IsFound = true, Games = games.ToDictionary(x => x.AppId) };

    private InstalledGame Game(uint appId, long size, string? prefix = null)
        => new() { AppId = appId, Path = Path.Combine(folder, appId.ToString()), SizeOnDisk = size, PrefixPath = prefix };

    private async Task<LibraryViewModel> Open(TimeSpan? interval = null)
    {
        LibraryViewModel library = test.Create(interval);
        test.Resumes(test.SignIn(
            new OwnedGame { AppId = 1, Name = "Alpha" },
            new OwnedGame { AppId = 2, Name = "Beta" },
            new OwnedGame { AppId = 3, Name = "Gamma" }));
        await library.Open(test.Session);
        library.Show(GameOwnership.Owned | GameOwnership.Backburner);
        return library;
    }

    private IGameEntry Entry(LibraryViewModel library, string name)
        => library.Games.Single(x => x.Name == name);
}
