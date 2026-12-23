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
    public void ASuggestionsMenuHasSuggestionsBeLessLikeIt()
    {
        test.Appraisals[1] = Appraisal.Love;
        window.Show();
        ((IMainViewModel)window.DataContext!).SignInCommand.Execute(null);
        Dispatcher.UIThread.RunJobs();
        library.ShowCommand.Execute(GameList.Recommended);
        Dispatcher.UIThread.RunJobs();
        library.Recommendations.FindCommand.Execute(null);
        Dispatcher.UIThread.RunJobs();
        CardPageView grid = Lists().GetVisualDescendants().OfType<CardPageView>().Single(x => x.IsEffectivelyVisible);
        Border card = grid.GetVisualDescendants().OfType<Border>().First(x => x.Name == "Card");
        uint appId = ((IGameCard)card.DataContext!).Entry.AppId;
        int count = library.Recommendations.Page.Cards.Count;

        Point corner = card.TranslatePoint(new(20, 20), window)!.Value;
        window.MouseDown(corner, MouseButton.Right);
        window.MouseUp(corner, MouseButton.Right);
        Dispatcher.UIThread.RunJobs();
        MenuFlyout menu = Assert.IsType<MenuFlyout>(card.ContextFlyout);
        MenuItem less = menu.Items.OfType<MenuItem>().Single(x => Equals(x.Header, "Less Like This"));
        Assert.True(less.IsVisible);
        Assert.True(less.IsEffectivelyEnabled);
        less.Command!.Execute(less.CommandParameter);
        menu.Hide();
        Dispatcher.UIThread.RunJobs();

        Assert.Equal(count - 1, library.Recommendations.Page.Cards.Count);
        Assert.DoesNotContain(library.Recommendations.Page.Cards, x => x.Entry.AppId == appId);
        SeedGroupView group = Lists().GetVisualDescendants().OfType<SeedGroupView>().First();
        group.FindControl<Expander>("GroupSection")!.IsExpanded = true;
        Dispatcher.UIThread.RunJobs();
        Assert.Equal("5 Drawn, 1 Less Like", group.FindControl<TextBlock>("GroupSummary")!.Text);
        Assert.True(group.FindControl<Expander>("RejectedSection")!.IsEffectivelyVisible);
        Assert.False(group.FindControl<Expander>("FavoredSection")!.IsVisible);
        window.Close();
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
        Assert.False(menu.Items.OfType<MenuItem>().Single(x => Equals(x.Header, "Less Like This")).IsVisible);
        MenuItem appraise = menu.Items.OfType<MenuItem>().Single(x => Equals(x.Header, "Appraise"));
        appraise.Command!.Execute(appraise.CommandParameter);
        menu.Hide();
        Dispatcher.UIThread.RunJobs();
        AppraisalView box = Lists().FindControl<AppraisalView>("AppraisalPage")!;
        Click(box.FindControl<Button>("FavoriteChoice")!);
        window.KeyPressQwerty(PhysicalKey.Escape, RawInputModifiers.None);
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
        // Alpha is drawn, and drawn games are not named.
        Assert.DoesNotContain(texts, x => x?.StartsWith("Similar to", StringComparison.Ordinal) == true);
        Assert.All(cards, card =>
        {
            Image banner = card.GetVisualDescendants().OfType<Image>().First();
            Assert.Equal(0, banner.FindAncestorOfType<Border>()!.TranslatePoint(default, card)!.Value.Y);
        });
        window.Close();
    }

    // On the dispatcher, as in the app, where the describing that runs at once never does so on two threads.
    [AvaloniaFact]
    public async Task UpdateOrderFloatsOverTheTopOfTheCardsWhereverTheyAreScrolledTo()
    {
        test.Appraisals[1] = Appraisal.Favorite;
        TaskCompletionSource answers = new();
        test.Described = new()
        {
            Tree = new DescriptorTree().Apply([new() { Kind = TreeChangeKind.Add, Name = "Ghosts", Definition = "Has ghosts." }]).Tree,
            Settings = new() { IsAllowed = true }
        };
        test.Describer.Setup(x => x.Describe(It.IsAny<PromptProvider>(), It.IsAny<IReadOnlyList<Descriptor>>(), It.IsAny<IReadOnlyList<GameDossier>>(), It.IsAny<CancellationToken>()))
            .Returns(async (PromptProvider _, IReadOnlyList<Descriptor> asked, IReadOnlyList<GameDossier> games, CancellationToken _) =>
            {
                await answers.Task;
                return games.Select(game => new GameReading
                {
                    AppId = game.Game.AppId,
                    Levels = asked.ToDictionary(x => x.Id, _ => game.Game.AppId is 1 or 15 ? DescriptorLevel.Core : DescriptorLevel.Absent)
                }).ToList();
            });
        window.Height = 500;
        window.Show();
        ((IMainViewModel)window.DataContext!).SignInCommand.Execute(null);
        Dispatcher.UIThread.RunJobs();
        library.ShowCommand.Execute(GameList.Recommended);
        await library.Recommendations.FindCommand.ExecuteAsync(null);
        Dispatcher.UIThread.RunJobs();
        RecommendationsView page = Lists().FindControl<RecommendationsView>("RecommendationsPage")!;
        Border floating = page.FindControl<Border>("UpdateOrderFloat")!;
        TitleBar bar = window.FindControl<TitleBar>("Caption")!;

        Assert.StartsWith("Describing 0 of ", bar.FindControl<TextBlock>("StatusText")!.Text, StringComparison.Ordinal);
        Assert.False(bar.FindControl<ProgressBar>("StatusProgress")!.IsIndeterminate);
        Assert.DoesNotContain(page.GetVisualDescendants().OfType<TextBlock>(), x => x.IsEffectivelyVisible && x.Text?.StartsWith("Describing", StringComparison.Ordinal) == true);
        Assert.False(floating.IsVisible);

        answers.SetResult();
        await Task.Delay(TimeSpan.FromMilliseconds(100), TestContext.Current.CancellationToken);
        Dispatcher.UIThread.RunJobs();

        CardPageView cards = page.FindControl<CardPageView>("RecommendationCards")!;
        Point at = floating.TranslatePoint(default, page)!.Value;
        Assert.True(floating.IsEffectivelyVisible);
        Assert.InRange(at.X + (floating.Bounds.Width / 2) - (page.Bounds.Width / 2), -1, 1);
        Assert.InRange(at.Y - cards.TranslatePoint(default, page)!.Value.Y, 0, 30);

        ScrollViewer scroller = cards.GetVisualDescendants().OfType<ScrollViewer>().First();
        scroller.Offset = new(0, 200);
        Dispatcher.UIThread.RunJobs();

        Assert.True(scroller.Offset.Y > 0);
        Assert.Equal(at, floating.TranslatePoint(default, page)!.Value);

        Click(page.FindControl<Button>("UpdateOrderButton")!);

        Assert.False(floating.IsVisible);
        window.Close();
    }

    [AvaloniaFact]
    public void SigningInIsToldInTheTopBar()
    {
        TaskCompletionSource<SteamSession> signedIn = new();
        test.Library
            .Setup(x => x.SignIn("user", "secret", It.IsAny<IAuthenticator>(), It.IsAny<IProgress<string>>(), It.IsAny<CancellationToken>()))
            .Returns((string _, string _, IAuthenticator _, IProgress<string> progress, CancellationToken _) =>
            {
                progress.Report("Connecting to Steam...");
                return signedIn.Task;
            });
        window.Show();
        ((IMainViewModel)window.DataContext!).SignInCommand.Execute(null);
        Dispatcher.UIThread.RunJobs();
        TitleBar bar = window.FindControl<TitleBar>("Caption")!;
        TextBlock status = bar.FindControl<TextBlock>("SignInStatusText")!;

        Assert.True(status.IsEffectivelyVisible);
        Assert.Equal("Connecting to Steam...", status.Text);
        Assert.Single(window.GetVisualDescendants().OfType<TextBlock>(), x => x.IsEffectivelyVisible && x.Text == "Connecting to Steam...");
        Assert.Single(window.GetVisualDescendants().OfType<ProgressBar>(), x => x.IsEffectivelyVisible);

        signedIn.SetResult(test.Session);
        Dispatcher.UIThread.RunJobs();

        Assert.False(status.IsEffectivelyVisible);
        window.Close();
    }

    [AvaloniaFact]
    public void ClickingACardShowsTheGamesDetails()
    {
        test.Appraisals[1] = Appraisal.Love;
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
        AppraisalView box = Lists().FindControl<AppraisalView>("AppraisalPage")!;
        Click(box.FindControl<Button>("FavoriteChoice")!);
        window.KeyPressQwerty(PhysicalKey.Escape, RawInputModifiers.None);
        Dispatcher.UIThread.RunJobs();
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
