namespace Markwardt.SteamCurator.Tests;

public sealed class DetailsSteamTests
{
    private readonly TestLibrary test = new();
    private readonly LibraryViewModel library;
    private readonly MainWindow window;

    public DetailsSteamTests()
    {
        test.Add(1, "Alpha");
        test.Store.Setup(x => x.GetDetails(1, "CA", It.IsAny<CancellationToken>()))
            .ReturnsAsync(new StoreGameDetails { Game = new() { AppId = 1, Name = "Alpha" }, DescriptionMarkup = "About this." });
        test.Library
            .Setup(x => x.SignIn("user", "secret", It.IsAny<IAuthenticator>(), It.IsAny<IProgress<string>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(test.Session);
        test.Resumes(test.SignIn(new OwnedGame { AppId = 1, Name = "Alpha" }));
        test.Defaults = new() { IncludedOwnership = GameOwnership.Owned };
        test.Steam = new SteamInstallation
        {
            IsFound = true,
            Games = new Dictionary<uint, InstalledGame> { [1] = new() { AppId = 1, Path = "/games/alpha", SizeOnDisk = 2L * 1024 * 1024 * 1024, PrefixPath = "/prefix/1" } },
            Settings = new Dictionary<uint, SteamAppSettings> { [1] = new() { LaunchOptions = "-windowed", CompatTool = "proton_9" } }
        };
        library = test.Create();
        MainViewModel viewModel = new(test.Library.Object, Mock.Of<ISteamGuardPrompt>(), Mock.Of<ISessionStore>(), library)
        {
            Username = "user",
            Password = "secret"
        };
        window = new() { DataContext = viewModel };
    }

    [AvaloniaFact]
    public void TheInfoPageOffersToPlayAnInstalledGame()
    {
        DetailsView details = Open();
        Button launch = details.FindControl<Button>("LaunchButton")!;

        Assert.True(launch.IsEffectivelyVisible);
        Assert.Equal("Play", launch.Content);
        Assert.True(details.FindControl<Button>("SteamMenuButton")!.IsEffectivelyVisible);

        launch.Command!.Execute(null);
        Dispatcher.UIThread.RunJobs();

        test.Links.Verify(x => x.Run(SteamAction.Play, 1), Times.Once);
        window.Close();
    }

    [AvaloniaFact]
    public void TheInfoPageOffersToInstallAGameThatIsNotInstalled()
    {
        test.Steam = new SteamInstallation { IsFound = true };
        DetailsView details = Open();
        Button launch = details.FindControl<Button>("LaunchButton")!;

        Assert.Equal("Install", launch.Content);

        launch.Command!.Execute(null);
        Dispatcher.UIThread.RunJobs();

        test.Links.Verify(x => x.Run(SteamAction.Install, 1), Times.Once);
        Assert.False(details.FindControl<Grid>("InstalledRow")!.IsVisible);
        Assert.False(details.FindControl<Grid>("LaunchOptionsRow")!.IsVisible);
        Assert.False(details.FindControl<Grid>("CompatibilityRow")!.IsVisible);
        window.Close();
    }

    [AvaloniaFact]
    public void TheInfoPageOffersNothingWhereSteamIsNotFound()
    {
        test.Steam = new SteamInstallation();
        DetailsView details = Open();

        Assert.False(details.FindControl<Button>("LaunchButton")!.IsVisible);
        Assert.False(details.FindControl<Button>("SteamMenuButton")!.IsVisible);
        window.Close();
    }

    [AvaloniaFact]
    public void TheOverviewTellsWhatIsInstalledAndHowItLaunches()
    {
        DetailsView details = Open();

        Assert.True(details.FindControl<Grid>("InstalledRow")!.IsEffectivelyVisible);
        Assert.Equal("Installed, 2.0 GB", TextOf(details, "InstalledRow"));
        Assert.Equal("-windowed", TextOf(details, "LaunchOptionsRow"));
        Assert.Equal("proton_9", TextOf(details, "CompatibilityRow"));
        window.Close();
    }

    [AvaloniaFact]
    public void TheSteamMenuOffersTheActionsThatApplyToAnInstalledGame()
    {
        DetailsView details = Open();
        Button button = details.FindControl<Button>("SteamMenuButton")!;
        MenuFlyout flyout = Assert.IsType<MenuFlyout>(button.Flyout);

        flyout.ShowAt(button);
        Dispatcher.UIThread.RunJobs();
        string[] shown = [.. flyout.Items.OfType<MenuItem>().Where(x => x.IsVisible).Select(x => (string)x.Header!)];
        flyout.Hide();

        Assert.Equal(["Uninstall", "Verify Files", "Open Install Folder", "Open Proton Prefix", "Show In Library", "Game Properties", "Open Store Page In Steam", "Open Community Hub"], shown);
        window.Close();
    }

    private DetailsView Open()
    {
        window.Show();
        ((IMainViewModel)window.DataContext!).SignInCommand.Execute(null);
        Dispatcher.UIThread.RunJobs();
        library.Games[0].OpenCommand.Execute(null);
        Dispatcher.UIThread.RunJobs();
        return window.FindControl<LibraryView>("Lists")!.FindControl<DetailsView>("DetailsPage")!;
    }

    private string? TextOf(DetailsView details, string row)
        => details.FindControl<Grid>(row)!.Children.OfType<TextBlock>().Single(x => !x.Classes.Contains("label")).Text;
}
