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
                .ReturnsAsync(new StoreGameDetails { Game = new() { AppId = id, Name = name }, Price = "$7.49", Platforms = ["Windows"], PlayerModes = ["Single-player"], InterfaceLanguages = ["English"], OriginalPrice = id == 1 ? "$14.99" : null, DiscountPercent = id == 1 ? 50 : 0, DescriptionMarkup = string.Concat(Enumerable.Repeat("About.\n\n", 80)) });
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
        library.Details!.ShowDetailsCommand.Execute(null);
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
        Assert.True(library.Details.IsOverviewShown);
        window.Close();
    }

    [AvaloniaFact]
    public void TheOverviewShowsTheDiscountAndBothPricesOnlyForADiscountedGame()
    {
        window.Show();
        ((IMainViewModel)window.DataContext!).SignInCommand.Execute(null);
        Dispatcher.UIThread.RunJobs();
        DetailsView details = window.FindControl<LibraryView>("Lists")!.FindControl<DetailsView>("DetailsPage")!;

        library.Games.First(x => x.AppId == 1).OpenCommand.Execute(null);
        Dispatcher.UIThread.RunJobs();

        Assert.True(details.FindControl<Border>("DiscountBadge")!.IsEffectivelyVisible);
        Assert.Equal("-50%", details.FindControl<Border>("DiscountBadge")!.GetVisualDescendants().OfType<TextBlock>().Single().Text);
        Assert.Equal("$14.99", details.FindControl<TextBlock>("OriginalPrice")!.Text);
        Assert.Equal("$7.49", details.FindControl<TextBlock>("DetailsPrice")!.Text);

        library.Games.First(x => x.AppId == 2).OpenCommand.Execute(null);
        Dispatcher.UIThread.RunJobs();

        Assert.False(details.FindControl<Border>("DiscountBadge")!.IsVisible);
        Assert.False(details.FindControl<TextBlock>("OriginalPrice")!.IsVisible);
        Assert.Equal("$7.49", details.FindControl<TextBlock>("DetailsPrice")!.Text);
        window.Close();
    }

    [AvaloniaFact]
    public void TheOverviewListsWhatTheStoreSaysAndHidesWhatItDoesNot()
    {
        window.Show();
        ((IMainViewModel)window.DataContext!).SignInCommand.Execute(null);
        Dispatcher.UIThread.RunJobs();
        DetailsView details = window.FindControl<LibraryView>("Lists")!.FindControl<DetailsView>("DetailsPage")!;

        library.Games.First(x => x.AppId == 1).OpenCommand.Execute(null);
        Dispatcher.UIThread.RunJobs();

        Assert.True(details.FindControl<Grid>("PlatformsRow")!.IsEffectivelyVisible);
        Assert.True(details.FindControl<Grid>("PlayersRow")!.IsEffectivelyVisible);
        Assert.True(details.FindControl<Grid>("InterfaceRow")!.IsEffectivelyVisible);
        Assert.True(details.FindControl<Grid>("PlayedRow")!.IsEffectivelyVisible);
        Assert.False(details.FindControl<Grid>("DeckRow")!.IsVisible);
        Assert.False(details.FindControl<Grid>("FeaturesRow")!.IsVisible);
        Assert.False(details.FindControl<Grid>("AudioRow")!.IsVisible);
        Assert.False(details.FindControl<Grid>("SubtitlesRow")!.IsVisible);
        Assert.Equal(
            details.FindControl<Grid>("PlatformsRow")!.ColumnDefinitions[1].ActualWidth,
            details.FindControl<Grid>("PlayersRow")!.ColumnDefinitions[1].ActualWidth,
            1.0);
        window.Close();
    }
}
