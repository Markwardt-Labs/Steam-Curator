namespace Markwardt.SteamCurator.Tests;

public sealed class SeedsViewTests
{
    private readonly TestLibrary test = new();
    private readonly LibraryViewModel library;
    private readonly MainWindow window;

    public SeedsViewTests()
    {
        test.Add(1, "Alpha", tags: 1);
        test.Add(2, "Beta", tags: 1);
        test.Add(3, "Gamma", tags: 1);
        test.Add(10, "Suggested ten", tags: 1);
        test.Add(11, "Suggested eleven", tags: 1);
        test.Appraisals[1] = Appraisal.Favorite;
        test.Similar[1] = [10];
        test.Similar[2] = [11];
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
        test.Resumes(test.SignIn(new OwnedGame { AppId = 1, Name = "Alpha" }, new OwnedGame { AppId = 2, Name = "Beta" }, new OwnedGame { AppId = 3, Name = "Gamma" }));
        window = new() { DataContext = viewModel };
    }

    [AvaloniaFact]
    public void TheSidebarHasTheSeedAboveRunThenItsGroupsAndTheGlobalFilters()
    {
        OpenRecommendations();
        SeedsView seeds = Seeds();
        ViewBarView bar = Lists().FindControl<ViewBarView>("SeedBar")!;
        RecommendationFiltersView filters = Lists().FindControl<RecommendationFiltersView>("RecommendationFilters")!;

        Assert.True(bar.IsEffectivelyVisible);
        Assert.Equal("Default", bar.FindControl<TextBlock>("ViewNameText")!.Text);
        Assert.Equal("Save as new seed", ToolTip.GetTip(bar.FindControl<Button>("SaveAsViewButton")!));
        Assert.True(Top(bar) < Top(Lists().FindControl<Button>("RunButton")!));
        Assert.Equal(["GROUP 1", "GROUP 2", "GROUP 3"], Groups().Select(x => x.FindControl<TextBlock>("GroupTitle")!.Text));
        Assert.All(Groups(), x => Assert.False(x.FindControl<Expander>("GroupSection")!.IsExpanded));
        Assert.All(Groups(), x => Assert.Equal("5 Drawn", x.FindControl<TextBlock>("GroupSummary")!.Text));
        Assert.False(seeds.FindControl<Expander>("RemovedSection")!.IsExpanded);
        Assert.True(filters.IsEffectivelyVisible);
        Assert.True(Top(seeds) + seeds.Bounds.Height <= Top(filters));
        Assert.Contains("GLOBAL FILTERS", Texts(Lists().FindControl<ScrollViewer>("RecommendationScroll")!));
        window.Close();
    }

    [AvaloniaFact]
    public void AGroupsDrawsAreChangedWithItsButtonsAndAllAreSetToNoneAtOnce()
    {
        OpenRecommendations();
        SeedGroupView group = Open(Groups()[0]);
        TextBlock draws = group.FindControl<TextBlock>("DrawText")!;

        Click(group.FindControl<Button>("FewerButton")!);
        Click(group.FindControl<Button>("FewerButton")!);
        Click(group.FindControl<Button>("MoreButton")!);

        Assert.Equal("4", draws.Text);
        Assert.Equal("4 Drawn", group.FindControl<TextBlock>("GroupSummary")!.Text);

        Button zero = Seeds().FindControl<Button>("ZeroSeedsButton")!;
        Click(zero);

        Assert.Equal("0", draws.Text);
        Assert.False(zero.IsEffectivelyEnabled);
        Assert.False(group.FindControl<Button>("FewerButton")!.IsEffectivelyEnabled);
        window.Close();
    }

    [AvaloniaFact]
    public void GamesAreFoundByNameAndAddedToAGroupAndTakenBack()
    {
        OpenRecommendations();
        SeedGroupView group = Open(Groups()[1]);
        GamePickerView picker = group.FindControl<GamePickerView>("Added")!;
        TextBox search = picker.FindControl<TextBox>("SearchBox")!;
        ItemsControl matches = picker.FindControl<ItemsControl>("MatchList")!;
        ItemsControl chosen = picker.FindControl<ItemsControl>("ChosenList")!;
        Assert.False(chosen.IsVisible);

        search.Text = "a";
        Dispatcher.UIThread.RunJobs();
        Assert.Equal(["Alpha", "Beta", "Gamma"], Texts(matches).Where(x => x != "Add"));

        Click(Named<Button>(matches, "AddButton")[1]);

        Assert.Equal(["Beta"], Texts(chosen).Where(x => x != "✕"));
        Assert.Equal("1 Added, 5 Drawn", group.FindControl<TextBlock>("GroupSummary")!.Text);
        Assert.Contains("active", Named<Button>(matches, "AddButton")[1].Classes);
        Assert.False(Named<Button>(matches, "AddButton")[1].IsEffectivelyEnabled);

        Click(chosen.GetVisualDescendants().OfType<Button>().Single());

        Assert.False(chosen.IsVisible);
        Assert.Equal("5 Drawn", group.FindControl<TextBlock>("GroupSummary")!.Text);
        window.Close();
    }

    [AvaloniaFact]
    public void AGroupHasFiltersOfItsOwn()
    {
        OpenRecommendations();
        SeedGroupView group = Open(Groups()[0]);
        group.FindControl<Expander>("GroupFilterSection")!.IsExpanded = true;
        Dispatcher.UIThread.RunJobs();
        RecommendationFiltersView filters = group.FindControl<RecommendationFiltersView>("GroupFilters")!;
        filters.FindControl<Expander>("RatingSection")!.IsExpanded = true;
        Dispatcher.UIThread.RunJobs();

        library.Recommendations.Seeds.Groups[0].Filters.Rating.MinimumText = "80";
        Dispatcher.UIThread.RunJobs();

        Assert.True(filters.IsEffectivelyVisible);
        Assert.Equal("5 Drawn, 1 Filter", group.FindControl<TextBlock>("GroupSummary")!.Text);
        Assert.Equal(0, library.Recommendations.Filters.ChosenCount);
        Assert.Equal(1, library.ChosenFilterCount);
        window.Close();
    }

    [AvaloniaFact]
    public void GroupsAreAddedAndRemoved()
    {
        OpenRecommendations();

        Click(Seeds().FindControl<Button>("AddGroupButton")!);
        Assert.Equal(4, Groups().Count);

        Click(Open(Groups()[0]).FindControl<Button>("RemoveGroupButton")!);

        Assert.Equal(["GROUP 1", "GROUP 2", "GROUP 3"], Groups().Select(x => x.FindControl<TextBlock>("GroupTitle")!.Text));
        window.Close();
    }

    [AvaloniaFact]
    public void RunningUsesTheSeedAndChangingItAfterwardsSaysTheResultsAreOld()
    {
        OpenRecommendations();
        SeedGroupView group = Open(Groups()[0]);
        group.FindControl<GamePickerView>("Added")!.FindControl<TextBox>("SearchBox")!.Text = "beta";
        Dispatcher.UIThread.RunJobs();
        Click(Named<Button>(group, "AddButton").Single());
        TextBlock stale = Lists().FindControl<RecommendationsView>("RecommendationsPage")!.FindControl<TextBlock>("StaleText")!;
        Assert.False(stale.IsEffectivelyVisible);

        Click(Lists().FindControl<Button>("RunButton")!);

        // Alpha is drawn, so only the game added is named.
        string[] notes = [.. Lists().FindControl<RecommendationsView>("RecommendationsPage")!.GetVisualDescendants().OfType<TextBlock>()
            .Select(x => x.Text).Where(x => x?.StartsWith("Similar to") == true).Select(x => x!)];
        Assert.Equal(["Similar to Beta"], notes);
        Assert.False(stale.IsEffectivelyVisible);

        Click(group.FindControl<Button>("FewerButton")!);

        Assert.True(stale.IsEffectivelyVisible);
        Assert.Equal("The seed has changed.", stale.Text);
        window.Close();
    }

    private void OpenRecommendations()
    {
        window.Show();
        ((IMainViewModel)window.DataContext!).SignInCommand.Execute(null);
        Dispatcher.UIThread.RunJobs();
        library.ShowCommand.Execute(GameList.Recommended);
        Dispatcher.UIThread.RunJobs();
    }

    private SeedGroupView Open(SeedGroupView group)
    {
        group.FindControl<Expander>("GroupSection")!.IsExpanded = true;
        Dispatcher.UIThread.RunJobs();
        return group;
    }

    private LibraryView Lists()
        => window.FindControl<LibraryView>("Lists")!;

    private SeedsView Seeds()
        => Lists().FindControl<SeedsView>("RecommendationSeeds")!;

    private List<SeedGroupView> Groups()
    {
        Dispatcher.UIThread.RunJobs();
        return Seeds().GetVisualDescendants().OfType<SeedGroupView>().ToList();
    }

    private double Top(Visual visual)
        => visual.TranslatePoint(default, window)!.Value.Y;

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
