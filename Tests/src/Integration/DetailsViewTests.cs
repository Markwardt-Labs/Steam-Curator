namespace Markwardt.SteamCurator.Tests;

public sealed class DetailsViewTests
{
    private readonly TestLibrary test = new();
    private readonly LibraryViewModel library;
    private readonly MainWindow window;

    public DetailsViewTests()
    {
        foreach ((uint id, string name) in new[] { (1u, "Alpha"), (2u, "Beta") })
        {
            test.Add(id, name);
            test.Store.Setup(x => x.GetDetails(id, "CA", It.IsAny<CancellationToken>()))
                .ReturnsAsync(new StoreGameDetails { Game = new() { AppId = id, Name = name }, DescriptionMarkup = string.Concat(Enumerable.Repeat("About.\n\n", 80)) });
        }

        test.Library
            .Setup(x => x.SignIn("user", "secret", It.IsAny<IAuthenticator>(), It.IsAny<IProgress<string>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(test.Session);
        test.Resumes(test.SignIn(new OwnedGame { AppId = 1, Name = "Alpha" }, new OwnedGame { AppId = 2, Name = "Beta" }));
        test.Defaults = new() { IncludedOwnership = GameOwnership.Owned };
        library = test.Create();
        MainViewModel viewModel = new(test.Library.Object, Mock.Of<ISteamGuardPrompt>(), Mock.Of<ISessionStore>(), library)
        {
            Username = "user",
            Password = "secret"
        };
        window = new() { DataContext = viewModel, Height = 600 };
    }

    [AvaloniaFact]
    public void AnotherGamesScreenStartsAtTheTop()
    {
        window.Show();
        ((IMainViewModel)window.DataContext!).SignInCommand.Execute(null);
        Dispatcher.UIThread.RunJobs();
        IGameEntry first = library.Games.First(x => x.AppId == 1);
        IGameEntry second = library.Games.First(x => x.AppId == 2);
        first.OpenCommand.Execute(null);
        Dispatcher.UIThread.RunJobs();
        ScrollViewer scroller = window.FindControl<LibraryView>("Lists")!.FindControl<DetailsView>("DetailsPage")!.FindControl<ScrollViewer>("Scroller")!;
        scroller.ScrollToEnd();
        Dispatcher.UIThread.RunJobs();
        Assert.True(scroller.Offset.Y > 0);

        library.CloseDetailsCommand.Execute(null);
        Dispatcher.UIThread.RunJobs();
        second.OpenCommand.Execute(null);
        Dispatcher.UIThread.RunJobs();

        Assert.Equal("Beta", library.Details!.Entry.Name);
        Assert.Equal(0, scroller.Offset.Y);
        window.Close();
    }
}
