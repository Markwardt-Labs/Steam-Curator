namespace Markwardt.SteamCurator.Tests;

public sealed class RecommendationViewTests
{
    private readonly TestLibrary test = new();
    private readonly LibraryViewModel library;
    private readonly MainWindow window;

    public RecommendationViewTests()
    {
        test.Add(1, "Alpha", tags: 1);
        for (uint appId = 10; appId < 16; appId++)
        {
            test.Add(appId, $"Suggested {appId}", tags: 1);
        }

        test.Add(11, "Suggested 11 with a name long enough that it has to wrap onto several lines of its card", tags: 1);
        test.Similar[1] = [10, 11, 12, 13, 14, 15];
        test.Defaults = new() { IncludedOwnership = GameOwnership.Owned };
        library = test.Create();
        MainViewModel viewModel = new(test.Library.Object, Mock.Of<ISteamGuardPrompt>(), Mock.Of<ISessionStore>(), library)
        {
            Username = "user",
            Password = "secret"
        };
        test.Library
            .Setup(x => x.SignIn("user", "secret", It.IsAny<IAuthenticator>(), It.IsAny<IProgress<string>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(test.Session);
        test.Resumes(test.SignIn(new OwnedGame { AppId = 1, Name = "Alpha" }));
        window = new() { DataContext = viewModel };
    }

    [AvaloniaFact]
    public void AGameIsAppraisedFromItsCardAndThenRecommendationsAreShownAsAGrid()
    {
        window.Show();
        ((IMainViewModel)window.DataContext!).SignInCommand.Execute(null);
        Dispatcher.UIThread.RunJobs();

        Border owned = Lists().FindControl<CardPageView>("ListPage")!.GetVisualDescendants().OfType<Border>().Single(x => x.Name == "Card");
        Point corner = owned.TranslatePoint(new(20, 20), window)!.Value;
        window.MouseDown(corner, MouseButton.Right);
        window.MouseUp(corner, MouseButton.Right);
        Dispatcher.UIThread.RunJobs();
        MenuFlyout menu = Assert.IsType<MenuFlyout>(owned.ContextFlyout);
        Assert.True(menu.IsOpen);
        MenuItem appraise = menu.Items.OfType<MenuItem>().Single(x => Equals(x.Header, "Appraise"));
        appraise.IsSubMenuOpen = true;
        Dispatcher.UIThread.RunJobs();
        MenuItem favorite = appraise.Items.OfType<MenuItem>().Single(x => Equals(x.Header, "Favorite"));
        Assert.NotNull(favorite.Command);
        Assert.Equal(Appraisal.Favorite, favorite.CommandParameter);
        favorite.Command.Execute(favorite.CommandParameter);
        menu.Hide();
        Dispatcher.UIThread.RunJobs();

        test.AppraisalStore.Verify(x => x.Set("user", 1, Appraisal.Favorite, It.IsAny<CancellationToken>()));

        ((IMainViewModel)window.DataContext!).Library.ShowCommand.Execute(GameList.Recommended);
        Dispatcher.UIThread.RunJobs();
        Assert.False(Lists().FindControl<CardPageView>("ListPage")!.IsEffectivelyVisible);
        Click(Lists().FindControl<Button>("RunButton")!);

        RecommendationsView page = Lists().FindControl<RecommendationsView>("RecommendationsPage")!;
        Assert.True(page.IsEffectivelyVisible);
        List<Control> cards = page.GetVisualDescendants().OfType<CardGrid>().Single().Children.ToList();
        Assert.Equal(6, cards.Count);
        Assert.Equal(cards[0].Bounds.Y, cards[1].Bounds.Y);
        Assert.True(cards[1].Bounds.X >= cards[0].Bounds.Right);
        Assert.True(cards[^1].Bounds.Y > cards[0].Bounds.Y);
        List<string?> texts = cards[0].GetVisualDescendants().OfType<TextBlock>().Select(x => x.Text).ToList();
        Assert.Contains("Suggested 10", texts);
        Assert.Contains("About Suggested 10", texts);
        Assert.Contains("Action", texts);
        Assert.Contains("Similar to Alpha", texts);
        Assert.All(cards, card =>
        {
            Image banner = card.GetVisualDescendants().OfType<Image>().First();
            Assert.Equal(0, banner.FindAncestorOfType<Border>()!.TranslatePoint(default, card)!.Value.Y);
        });
        window.Close();
    }

    [AvaloniaFact]
    public void ClickingACardShowsTheGamesDetails()
    {
        test.Appraisals[1] = Appraisal.Like;
        test.Store.Setup(x => x.GetDetails(10, It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new StoreGameDetails { Game = new() { AppId = 10, Name = "Suggested 10" } });
        window.Show();
        ((IMainViewModel)window.DataContext!).SignInCommand.Execute(null);
        Dispatcher.UIThread.RunJobs();
        ((IMainViewModel)window.DataContext!).Library.ShowCommand.Execute(GameList.Recommended);
        Dispatcher.UIThread.RunJobs();
        Click(Lists().FindControl<Button>("RunButton")!);

        Button card = Lists().FindControl<RecommendationsView>("RecommendationsPage")!
            .GetVisualDescendants().OfType<Button>().First(x => x.Classes.Contains("card"));
        card.Command!.Execute(null);
        Dispatcher.UIThread.RunJobs();

        DetailsView details = Lists().FindControl<DetailsView>("DetailsPage")!;
        Assert.True(details.IsEffectivelyVisible);
        Assert.Equal(10u, library.Details!.Entry.AppId);

        Button appraise = details.FindControl<AppraisalButton>("DetailsAppraisal")!.FindControl<Button>("Choose")!;
        Click(appraise);
        MenuFlyout menu = Assert.IsType<MenuFlyout>(appraise.Flyout);
        Assert.True(menu.IsOpen);
        MenuItem favorite = menu.Items.OfType<MenuItem>().Single(x => Equals(x.Header, "Favorite"));
        favorite.Command!.Execute(favorite.CommandParameter);
        menu.Hide();
        Button track = details.FindControl<TrackingButton>("DetailsTracking")!.FindControl<Button>("Choose")!;
        Click(track);
        MenuFlyout levels = Assert.IsType<MenuFlyout>(track.Flyout);
        MenuItem priority = levels.Items.OfType<MenuItem>().Single(x => Equals(x.Header, "Prioritize"));
        priority.Command!.Execute(priority.CommandParameter);
        levels.Hide();

        Assert.Equal("Favorite", appraise.Content);
        Assert.Contains("liked", appraise.Classes);
        test.Account.Verify(x => x.SetWishlisted(test.Web, 10, true, It.IsAny<CancellationToken>()));
        test.TrackedStore.Verify(x => x.Set("user", 10, Tracking.Priority, It.IsAny<CancellationToken>()), Times.Once);
        Assert.Equal("Priority", track.Content);
        Assert.Contains("priority", track.Classes);
        window.Close();
    }

    private LibraryView Lists()
        => window.FindControl<LibraryView>("Lists")!;

    private void Click(Button button)
    {
        Dispatcher.UIThread.RunJobs();
        Point center = button.TranslatePoint(new(button.Bounds.Width / 2, button.Bounds.Height / 2), window)!.Value;
        window.MouseDown(center, MouseButton.Left);
        window.MouseUp(center, MouseButton.Left);
        Dispatcher.UIThread.RunJobs();
    }
}
