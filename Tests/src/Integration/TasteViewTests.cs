namespace Markwardt.SteamCurator.Tests;

public sealed class TasteViewTests
{
    private readonly TestLibrary test = new();
    private readonly LibraryViewModel library;
    private readonly MainWindow window;

    public TasteViewTests()
    {
        test.Add(1, "Alpha", tags: 1);
        test.Add(2, "Beta", tags: 1);
        test.Add(3, "Gamma", tags: 2);
        test.Add(4, "Delta", tags: 2);
        test.Add(10, "Suggested ten", tags: 1);
        test.Appraisals[1] = Appraisal.Favorite;
        test.Appraisals[2] = Appraisal.Favorite;
        test.Appraisals[3] = Appraisal.Dislike;
        test.Appraisals[4] = Appraisal.Dislike;
        test.Similar[1] = [10];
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
        test.Resumes(test.SignIn(
            new OwnedGame { AppId = 1, Name = "Alpha" }, new OwnedGame { AppId = 2, Name = "Beta" }, new OwnedGame { AppId = 3, Name = "Gamma" }, new OwnedGame { AppId = 4, Name = "Delta" }));
        window = new() { DataContext = viewModel };
    }

    [AvaloniaFact]
    public void TheTasteIsAClosedSectionBetweenTheSeedsAndTheRecommendationFilters()
    {
        Open();
        TasteView taste = Taste();

        ((IMainViewModel)window.DataContext!).Library.ShowCommand.Execute(GameList.Recommended);
        Dispatcher.UIThread.RunJobs();

        SeedsView seeds = Lists().FindControl<SeedsView>("RecommendationSeeds")!;
        RecommendationFiltersView filters = Lists().FindControl<RecommendationFiltersView>("RecommendationFilters")!;
        Assert.True(taste.IsEffectivelyVisible);
        Assert.False(taste.FindControl<Expander>("TasteSection")!.IsExpanded);
        Assert.Equal("Learned", taste.FindControl<TextBlock>("TasteSummary")!.Text);
        Assert.Equal(["TASTE"], taste.GetVisualDescendants().OfType<TextBlock>().Where(x => x.Classes.Contains("label") && x.IsEffectivelyVisible).Select(x => x.Text));
        Assert.True(seeds.TranslatePoint(new(0, seeds.Bounds.Height), window)!.Value.Y <= taste.TranslatePoint(default, window)!.Value.Y);
        Assert.True(taste.TranslatePoint(new(0, taste.Bounds.Height), window)!.Value.Y <= filters.TranslatePoint(default, window)!.Value.Y);
        window.Close();
    }

    [AvaloniaFact]
    public void BeforeASearchTheTasteSaysToRunAndAfterwardsListsWhatTheGamesLeanTowardAndAwayFrom()
    {
        OpenTaste();
        TasteView taste = Taste();
        TextBlock hint = taste.FindControl<TextBlock>("NothingLearnedText")!;
        Assert.True(hint.IsEffectivelyVisible);
        Assert.False(taste.FindControl<ItemsControl>("LikedList")!.IsEffectivelyVisible);

        Click(Lists().FindControl<Button>("RunButton")!);

        Assert.False(hint.IsEffectivelyVisible);
        Assert.Equal(["Action"], Texts(taste.FindControl<ItemsControl>("LikedList")!));
        Assert.Equal(["Puzzle"], Texts(taste.FindControl<ItemsControl>("DislikedList")!));
        window.Close();
    }

    [AvaloniaFact]
    public void TagsAreFoundPinnedAndUnpinnedAndTheResultsAreNotedAsOld()
    {
        OpenTaste();
        TasteView taste = Taste();
        TextBox search = taste.FindControl<TextBox>("TasteSearchBox")!;
        ItemsControl matches = taste.FindControl<ItemsControl>("TasteMatchList")!;
        ItemsControl pinned = taste.FindControl<ItemsControl>("PinnedList")!;
        Button reset = taste.FindControl<Button>("ResetTasteButton")!;
        Assert.False(reset.IsEffectivelyVisible);
        Click(Lists().FindControl<Button>("RunButton")!);
        TextBlock stale = Lists().FindControl<RecommendationsView>("RecommendationsPage")!.FindControl<TextBlock>("StaleText")!;
        Assert.False(stale.IsEffectivelyVisible);

        search.Text = "hor";
        Dispatcher.UIThread.RunJobs();
        Assert.Equal(["Horror"], Texts(matches).Where(x => x is not ("Like" or "Dislike")));

        Click(Named<Button>(matches, "LikeButton").Single());

        Assert.Contains("active", Named<Button>(matches, "LikeButton").Single().Classes);
        Assert.DoesNotContain("active", Named<Button>(matches, "DislikeButton").Single().Classes);
        Assert.False(Named<Button>(matches, "LikeButton").Single().IsEffectivelyEnabled);
        Assert.Equal(["Horror"], Texts(pinned).Where(x => x != "✕"));
        Assert.Equal("1 Liked", taste.FindControl<TextBlock>("TasteSummary")!.Text);
        Assert.True(reset.IsEffectivelyVisible);
        Assert.True(stale.IsEffectivelyVisible);

        Click(Named<Button>(matches, "DislikeButton").Single());

        Assert.Equal("1 Disliked", taste.FindControl<TextBlock>("TasteSummary")!.Text);

        Click(pinned.GetVisualDescendants().OfType<Button>().Single());

        Assert.Equal("Learned", taste.FindControl<TextBlock>("TasteSummary")!.Text);
        Assert.False(pinned.IsEffectivelyVisible);
        Assert.False(reset.IsEffectivelyVisible);

        Click(Named<Button>(matches, "LikeButton").Single());
        Click(reset);

        Assert.Equal("Learned", taste.FindControl<TextBlock>("TasteSummary")!.Text);
        Assert.False(reset.IsEffectivelyVisible);
        window.Close();
    }

    private void Open()
    {
        window.Show();
        ((IMainViewModel)window.DataContext!).SignInCommand.Execute(null);
        Dispatcher.UIThread.RunJobs();
    }

    private void OpenTaste()
    {
        Open();
        ((IMainViewModel)window.DataContext!).Library.ShowCommand.Execute(GameList.Recommended);
        Dispatcher.UIThread.RunJobs();
        Taste().FindControl<Expander>("TasteSection")!.IsExpanded = true;
        Dispatcher.UIThread.RunJobs();
    }

    private LibraryView Lists()
        => window.FindControl<LibraryView>("Lists")!;

    private TasteView Taste()
        => Lists().FindControl<TasteView>("RecommendationTaste")!;

    private List<T> Named<T>(Visual within, string name)
        where T : Control
        => within.GetVisualDescendants().OfType<T>().Where(x => x.Name == name).ToList();

    private List<string> Texts(Visual within)
        => [.. within.GetVisualDescendants().OfType<TextBlock>().Where(x => x.IsEffectivelyVisible).Select(x => x.Text ?? string.Empty)];

    private void Click(Button button)
    {
        Dispatcher.UIThread.RunJobs();
        button.BringIntoView();
        Dispatcher.UIThread.RunJobs();
        Point center = button.TranslatePoint(new(button.Bounds.Width / 2, button.Bounds.Height / 2), window)!.Value;
        window.MouseDown(center, MouseButton.Left);
        window.MouseUp(center, MouseButton.Left);
        Dispatcher.UIThread.RunJobs();
    }
}
