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
    public void TheSeedsAreAClosedSectionAboveTheRecommendationFiltersOnly()
    {
        Open();
        SeedsView seeds = Seeds();

        ((IMainViewModel)window.DataContext!).Library.ShowCommand.Execute(GameList.Recommended);
        Dispatcher.UIThread.RunJobs();

        Expander section = seeds.FindControl<Expander>("SeedSection")!;
        RecommendationFiltersView filters = Lists().FindControl<RecommendationFiltersView>("RecommendationFilters")!;
        Assert.True(seeds.IsEffectivelyVisible);
        Assert.False(section.IsExpanded);
        Assert.Equal("Default", seeds.FindControl<TextBlock>("SeedSummary")!.Text);
        Assert.Equal(["SEEDS"], seeds.GetVisualDescendants().OfType<TextBlock>().Where(x => x.Classes.Contains("label") && x.IsEffectivelyVisible).Select(x => x.Text));
        Assert.True(seeds.TranslatePoint(new(0, seeds.Bounds.Height), window)!.Value.Y <= filters.TranslatePoint(default, window)!.Value.Y);
        Assert.True(filters.IsEffectivelyVisible);
        Assert.True(Lists().FindControl<Button>("RunButton")!.TranslatePoint(default, window)!.Value.Y < seeds.TranslatePoint(default, window)!.Value.Y);
        window.Close();
    }

    [AvaloniaFact]
    public void TheCountsAreChangedWithTheirButtonsAndPutBackByReset()
    {
        OpenSeeds();
        SeedsView seeds = Seeds();
        Button reset = seeds.FindControl<Button>("ResetSeedsButton")!;
        ItemsControl counts = seeds.FindControl<ItemsControl>("SeedCountList")!;
        Assert.Equal(["Favorite", "12", "Love", "6", "Like", "4"], Texts(counts).Where(x => x is not ("−" or "+")));
        Assert.False(reset.IsEffectivelyVisible);

        Click(Named<Button>(counts, "FewerButton")[0]);
        Click(Named<Button>(counts, "FewerButton")[0]);
        Click(Named<Button>(counts, "MoreButton")[2]);

        Assert.Equal(["10", "6", "5"], Named<TextBlock>(counts, "CountText").Select(x => x.Text));
        Assert.Equal("10/6/5 Drawn", seeds.FindControl<TextBlock>("SeedSummary")!.Text);
        Assert.True(reset.IsEffectivelyVisible);

        Click(reset);

        Assert.Equal(["12", "6", "4"], Named<TextBlock>(counts, "CountText").Select(x => x.Text));
        Assert.Equal("Default", seeds.FindControl<TextBlock>("SeedSummary")!.Text);
        Assert.False(reset.IsEffectivelyVisible);
        window.Close();
    }

    [AvaloniaFact]
    public void ACountStopsAtNone()
    {
        OpenSeeds();
        ItemsControl counts = Seeds().FindControl<ItemsControl>("SeedCountList")!;
        Button fewer = Named<Button>(counts, "FewerButton")[2];

        for (int i = 0; i < 6; i++)
        {
            fewer.Command!.Execute(null);
        }

        Dispatcher.UIThread.RunJobs();
        Assert.Equal("0", Named<TextBlock>(counts, "CountText")[2].Text);
        Assert.False(fewer.IsEffectivelyEnabled);
        window.Close();
    }

    [AvaloniaFact]
    public void EveryCountIsSetToNoneAtOnce()
    {
        OpenSeeds();
        SeedsView seeds = Seeds();
        Button zero = seeds.FindControl<Button>("ZeroSeedsButton")!;
        ItemsControl counts = seeds.FindControl<ItemsControl>("SeedCountList")!;
        Assert.True(zero.IsEffectivelyEnabled);

        Click(zero);

        Assert.Equal(["0", "0", "0"], Named<TextBlock>(counts, "CountText").Select(x => x.Text));
        Assert.Equal("0/0/0 Drawn", seeds.FindControl<TextBlock>("SeedSummary")!.Text);
        Assert.False(zero.IsEffectivelyEnabled);

        Click(seeds.FindControl<Button>("ResetSeedsButton")!);

        Assert.Equal(["12", "6", "4"], Named<TextBlock>(counts, "CountText").Select(x => x.Text));
        Assert.True(zero.IsEffectivelyEnabled);
        window.Close();
    }

    [AvaloniaFact]
    public void GamesAreFoundByNameAndAddedOrRemovedAndTakenBack()
    {
        OpenSeeds();
        SeedsView seeds = Seeds();
        TextBox search = seeds.FindControl<TextBox>("SeedSearchBox")!;
        ItemsControl matches = seeds.FindControl<ItemsControl>("SeedMatchList")!;
        ItemsControl addedList = seeds.FindControl<ItemsControl>("AddedList")!;
        ItemsControl removedList = seeds.FindControl<ItemsControl>("RemovedList")!;
        Assert.True(seeds.FindControl<TextBlock>("NoAddedText")!.IsEffectivelyVisible);
        Assert.False(addedList.IsVisible);

        search.Text = "a";
        Dispatcher.UIThread.RunJobs();
        Assert.Equal(["Alpha", "Beta", "Gamma"], Texts(matches).Where(x => x is not ("Add" or "Remove")));

        Click(Named<Button>(matches, "AddButton")[0]);
        Click(Named<Button>(matches, "RemoveButton")[1]);

        Assert.Equal(["Alpha"], Texts(addedList).Where(x => x != "✕"));
        Assert.Equal(["Beta"], Texts(removedList).Where(x => x != "✕"));
        Assert.False(seeds.FindControl<TextBlock>("NoAddedText")!.IsVisible);
        Assert.False(seeds.FindControl<TextBlock>("NoRemovedText")!.IsVisible);
        Assert.Equal("1 Added, 1 Removed", seeds.FindControl<TextBlock>("SeedSummary")!.Text);
        Assert.Contains("active", Named<Button>(matches, "AddButton")[0].Classes);
        Assert.DoesNotContain("active", Named<Button>(matches, "AddButton")[2].Classes);
        Assert.Contains("active", Named<Button>(matches, "RemoveButton")[1].Classes);
        Assert.False(Named<Button>(matches, "AddButton")[0].IsEffectivelyEnabled);

        Click(addedList.GetVisualDescendants().OfType<Button>().Single());

        Assert.False(addedList.IsVisible);
        Assert.Equal("1 Removed", seeds.FindControl<TextBlock>("SeedSummary")!.Text);

        Click(seeds.FindControl<Button>("ResetSeedsButton")!);

        Assert.Equal(string.Empty, search.Text);
        Assert.Empty(matches.GetVisualDescendants().OfType<Button>());
        Assert.False(removedList.IsVisible);
        window.Close();
    }

    [AvaloniaFact]
    public void RunningUsesTheSeedsAndChangingThemAfterwardsSaysTheResultsAreOld()
    {
        OpenSeeds();
        SeedsView seeds = Seeds();
        TextBox search = seeds.FindControl<TextBox>("SeedSearchBox")!;
        search.Text = "beta";
        Dispatcher.UIThread.RunJobs();
        Click(Named<Button>(seeds.FindControl<ItemsControl>("SeedMatchList")!, "AddButton").Single());
        TextBlock stale = Lists().FindControl<RecommendationsView>("RecommendationsPage")!.FindControl<TextBlock>("StaleText")!;
        Assert.False(stale.IsEffectivelyVisible);

        Click(Lists().FindControl<Button>("RunButton")!);

        string[] notes = [.. Lists().FindControl<RecommendationsView>("RecommendationsPage")!.GetVisualDescendants().OfType<TextBlock>()
            .Select(x => x.Text).Where(x => x?.StartsWith("Similar to") == true).Select(x => x!)];
        Assert.Equal(["Similar to Alpha", "Similar to Beta"], notes.Order());
        Assert.False(stale.IsEffectivelyVisible);

        Click(Named<Button>(seeds.FindControl<ItemsControl>("SeedCountList")!, "FewerButton")[0]);

        Assert.True(stale.IsEffectivelyVisible);
        Assert.Equal("The filters or seeds have changed.", stale.Text);
        window.Close();
    }

    private void Open()
    {
        window.Show();
        ((IMainViewModel)window.DataContext!).SignInCommand.Execute(null);
        Dispatcher.UIThread.RunJobs();
    }

    private void OpenSeeds()
    {
        Open();
        ((IMainViewModel)window.DataContext!).Library.ShowCommand.Execute(GameList.Recommended);
        Dispatcher.UIThread.RunJobs();
        Seeds().FindControl<Expander>("SeedSection")!.IsExpanded = true;
        Dispatcher.UIThread.RunJobs();
    }

    private LibraryView Lists()
        => window.FindControl<LibraryView>("Lists")!;

    private SeedsView Seeds()
        => Lists().FindControl<SeedsView>("RecommendationSeeds")!;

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
