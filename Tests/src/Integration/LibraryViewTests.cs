namespace Markwardt.SteamCurator.Tests;

public sealed class LibraryViewTests
{
    private readonly TestLibrary test = new();
    private readonly LibraryViewModel library;
    private readonly MainWindow window;

    public LibraryViewTests()
    {
        test.Add(1, "Alpha", 70, 100, 1);
        test.Add(2, "Beta", 90, 100, 2);
        test.Wishlist.Add(2);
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
        test.Resumes(test.SignIn([.. Enumerable.Range(1, 80).Select(x => new OwnedGame { AppId = (uint)(x + 100), Name = $"Filler {x:00}" }), new() { AppId = 1, Name = "Alpha", LastPlayed = DateTimeOffset.UtcNow }]));
        window = new() { DataContext = viewModel };
    }

    [AvaloniaFact]
    public void OwnershipButtonsChooseTheGames()
    {
        test.Defaults = new();
        test.Found(1, 2);
        Open();
        Assert.Equal(["Beta"], library.Games.Select(x => x.Name));
        Assert.False(Find<Button>("RunButton").IsEffectivelyVisible);

        ItemsControl ownership = Sidebar<ItemsControl>("StatusList");
        Assert.True(ownership.IsEffectivelyVisible);
        Assert.Equal(["Owned", "Shared", "Installed", "Unreleased"], Texts(ownership).Where(x => x is not ("+" or "−" or null)));

        Expand(Find<FilterPanelView>("Filters"), "TrackingSection");
        Click(Ownership("include", "Backburner", "TrackingList"));
        Assert.Equal(GameOwnership.Backburner, library.Ownership.Included);
        Assert.Contains(Texts(Games()), x => x == "Beta");

        Click(Ownership("include", "Owned"));
        Assert.Equal(GameOwnership.Owned | GameOwnership.Backburner, library.Ownership.Included);
        Assert.Equal(82, library.Games.Count);

        Click(Ownership("include", "Backburner", "TrackingList"));
        Assert.Equal(GameOwnership.Owned, library.Ownership.Included);
        Assert.Contains(Texts(Games()), x => x == "Alpha");

        window.Close();
    }

    [AvaloniaFact]
    public void TheTrackingSectionTargetsALevel()
    {
        test.Defaults = new();
        Open();
        FilterPanelView filters = Find<FilterPanelView>("Filters");
        Expand(filters, "TrackingSection");

        ItemsControl levels = Sidebar<ItemsControl>("TrackingList");
        Assert.True(levels.IsEffectivelyVisible);
        Assert.Equal(["Priority", "Tracked", "Backburner", "Dismissed"], Texts(levels).Where(x => x is not ("+" or "−" or null)));

        Click(Ownership("include", "Priority", "TrackingList"));
        Assert.Equal(GameOwnership.Priority, library.Ownership.Included);
        Assert.Equal("Priority", library.Ownership.TrackingSummary);
        Assert.Empty(library.Ownership.StatusSummary);

        Click(Ownership("exclude", "Backburner", "TrackingList"));
        Assert.Equal(GameOwnership.Backburner, library.Ownership.Excluded);
        Assert.Equal("Priority, No Backburner", library.Ownership.TrackingSummary);
        window.Close();
    }

    [AvaloniaFact]
    public void TheTitleBarHoldsTheNameAndTheAccountNameAndThereAreNoTabs()
    {
        Open();
        TitleBar caption = window.FindControl<TitleBar>("Caption")!;

        foreach (double width in new[] { 1000d, 1600d })
        {
            window.Width = width;
            Dispatcher.UIThread.RunJobs();
            TextBlock name = Find<TextBlock>("BreadcrumbText");
            Button account = Find<Button>("AccountButton");
            Button minimize = Find<Button>("MinimizeButton");

            Assert.True(name.IsEffectivelyVisible && account.IsEffectivelyVisible);
            Assert.Equal("Curator", name.Text);
            Assert.False(Find<Button>("BackButton").IsEffectivelyVisible);
            Assert.True(Right(name) <= Left(account) + 1);
            Assert.True(Right(account) <= Left(minimize));
            Assert.True(account.Bounds.Height <= caption.Bounds.Height);
            Assert.InRange(caption.Bounds.Height, 1, 34);

            // The games come straight under the title bar.
            Assert.Equal(
                caption.TranslatePoint(new(0, caption.Bounds.Height), window)!.Value.Y,
                window.FindControl<LibraryView>("Lists")!.TranslatePoint(default, window)!.Value.Y,
                1.0);
        }

        Assert.Equal("user", Find<TextBlock>("AccountText").Text);
        Assert.DoesNotContain(window.GetVisualDescendants().OfType<Button>(), x => x.Classes.Contains("tab"));
        window.Close();

        double Left(Control control)
            => control.TranslatePoint(default, window)!.Value.X;

        double Right(Control control)
            => control.TranslatePoint(new(control.Bounds.Width, 0), window)!.Value.X;
    }

    [AvaloniaFact]
    public void RecommendShowsTheRecommendationsAndTheBackArrowReturnsToTheGames()
    {
        Open();
        TextBlock name = Find<TextBlock>("BreadcrumbText");
        double start = name.TranslatePoint(default, window)!.Value.X;

        Recommend();

        Assert.Equal(GameList.Recommended, library.List);
        Assert.Equal("Curator > Recommend", name.Text);
        Assert.True(Find<Button>("RunButton").IsEffectivelyVisible);
        Button back = Find<Button>("BackButton");
        Assert.True(back.IsEffectivelyVisible);
        Assert.True(back.TranslatePoint(new(back.Bounds.Width, 0), window)!.Value.X <= start);
        Assert.Equal(start, name.TranslatePoint(default, window)!.Value.X);

        Click(back);

        Assert.Equal(GameList.All, library.List);
        Assert.Equal("Curator", name.Text);
        Assert.False(back.IsEffectivelyVisible);
        Assert.Equal(start, name.TranslatePoint(default, window)!.Value.X);
        Assert.False(Find<Button>("RunButton").IsEffectivelyVisible);
        window.Close();
    }

    [AvaloniaFact]
    public void TheBreadcrumbAndTheBackArrowFollowAGameOpenedFromTheRecommendations()
    {
        Open();
        IGameEntry game = library.Games[0];
        Recommend();

        game.OpenCommand.Execute(null);
        Dispatcher.UIThread.RunJobs();

        Assert.Equal($"Curator > Recommend > {game.Name}", Find<TextBlock>("BreadcrumbText").Text);

        Click(Find<Button>("BackButton"));
        Assert.Equal("Curator > Recommend", Find<TextBlock>("BreadcrumbText").Text);
        Assert.True(Find<RecommendationsView>("RecommendationsPage").IsEffectivelyVisible);

        Click(Find<Button>("BackButton"));
        Assert.Equal("Curator", Find<TextBlock>("BreadcrumbText").Text);
        Assert.True(Games().IsEffectivelyVisible);
        window.Close();
    }

    [AvaloniaFact]
    public void ALongBreadcrumbIsCutShortOnlyWhereTheWindowHasNoRoomForIt()
    {
        string longName = string.Join(' ', Enumerable.Repeat("Alpha", 30));
        test.Resumes(test.SignIn(new OwnedGame { AppId = 999, Name = longName }));
        window.Width = 3000;
        Open();
        library.Games[0].OpenCommand.Execute(null);
        Dispatcher.UIThread.RunJobs();
        TextBlock name = Find<TextBlock>("BreadcrumbText");
        double whole = name.Bounds.Width;

        window.Width = 1000;
        Dispatcher.UIThread.RunJobs();

        Assert.True(whole > 600);
        Assert.True(name.Bounds.Width < whole);
        Assert.True(name.TranslatePoint(new(name.Bounds.Width, 0), window)!.Value.X <= Find<Button>("AccountButton").TranslatePoint(default, window)!.Value.X);
        window.Close();
    }

    [AvaloniaFact]
    public void TheGamesAndTheRecommendationsStartLevelWithTheSidebar()
    {
        Open();
        double Top(Control control)
            => control.TranslatePoint(default, window)!.Value.Y;
        double top = Top(Find<ViewBarView>("ViewBar"));

        Assert.Equal(top, Top(Games()));

        Recommend();
        Assert.Equal(top, Top(Find<Button>("RunButton")));
        Assert.Equal(top, Top(Find<RecommendationsView>("RecommendationsPage")));
        Assert.DoesNotContain(Texts(Find<Grid>("Browser")), x => x is "All games" or "Your games" or "Recommended for you" or "← Back");
        window.Close();
    }

    [AvaloniaFact]
    public void TheRecommendationsSidebarHasRunAndTheFilterSectionsInAScrollingList()
    {
        Open();
        library.NameFilter = "a";
        library.Tags.Choices.Single(x => x.Name == "Action").IncludeCommand.Execute(null);
        Control[] gamesOnly = [Find<ViewBarView>("ViewBar"), Find<TextBox>("FilterBox"), Find<FilterPanelView>("Filters")];

        Recommend();

        Button run = Find<Button>("RunButton");
        RecommendationFiltersView filters = Find<RecommendationFiltersView>("RecommendationFilters");
        Assert.Equal("Run", run.Content);
        Assert.True(run.IsEffectivelyEnabled);
        Assert.All(gamesOnly, x => Assert.False(x.IsEffectivelyVisible));
        Assert.True(filters.IsEffectivelyVisible);
        List<Expander> sections = filters.GetVisualDescendants().OfType<Expander>().ToList();
        Assert.Equal(["TypeSection", "RatingSection", "ReviewCountSection", "ReleaseSection", "PriceSection", "DiscountSection", "TagSection", "DescriptorSection"], sections.Select(x => x.Name));
        Assert.All(sections, x => Assert.False(x.IsExpanded));
        Assert.Equal(["TYPE", "RATING", "REVIEW COUNT", "RELEASE DATE", "PRICE", "DISCOUNT", "TAGS", "DESCRIPTORS"], filters.GetVisualDescendants().OfType<TextBlock>().Where(x => x.Classes.Contains("label")).Select(x => x.Text));
        Expand(filters, "TypeSection");
        Expand(filters, "TagSection");
        ItemsControl traits = filters.FindControl<ItemsControl>("TraitList")!;
        ListBox tags = filters.FindControl<ListBox>("TagList")!;
        Assert.Equal(["Singleplayer", "Multiplayer", "Cooperative", "Adult"], Texts(traits).Where(x => x is not ("+" or "−" or null)));
        Assert.Equal(["Action", "Horror", "Puzzle"], Texts(tags).Where(x => x is not ("+" or "−" or null)));
        Assert.DoesNotContain(filters.GetVisualDescendants().OfType<Button>(), x => x.Classes.Contains("active"));

        // Run leads, and the sections scroll in what is left down to the switch.
        double Top(Control control)
            => control.TranslatePoint(default, window)!.Value.Y;
        ToggleSwitch details = Find<ToggleSwitch>("DetailToggle");
        ScrollViewer scroll = Find<ScrollViewer>("RecommendationScroll");
        Assert.True(Top(run) + run.Bounds.Height <= Top(scroll));
        Assert.True(details.IsEffectivelyVisible);
        Assert.True(Top(scroll) + scroll.Bounds.Height <= Top(details));

        Click(tags.GetVisualDescendants().OfType<Button>()
            .First(x => x.Classes.Contains("exclude") && x.DataContext is ITagChoice { Name: "Puzzle" }));
        Click(traits.GetVisualDescendants().OfType<Button>()
            .First(x => x.Classes.Contains("include") && x.DataContext is ITagChoice { Name: "Singleplayer" }));
        Click(Find<Button>("HideFiltersButton"));
        Assert.True(Find<Border>("ChosenFiltersBadge").IsEffectivelyVisible);
        Assert.Equal(2, library.ChosenFilterCount);
        Click(Find<Button>("ShowFiltersButton"));

        Click(Find<Button>("BackButton"));

        Assert.All(gamesOnly, x => Assert.True(x.IsEffectivelyVisible));
        Assert.False(run.IsEffectivelyVisible);
        Assert.False(filters.IsEffectivelyVisible);
        Assert.Equal(["Action"], library.Tags.Choices.Where(x => x.IsIncluded).Select(x => x.Name));
        Assert.Empty(library.Tags.Excluded);
        Assert.Equal("a", library.NameFilter);
        window.Close();
    }

    [AvaloniaFact]
    public void TheAccountNameOpensItsOptions()
    {
        Open();
        Button account = Find<Button>("AccountButton");

        Click(account);

        MenuFlyout menu = Assert.IsType<MenuFlyout>(account.Flyout);
        Assert.True(menu.IsOpen);
        List<MenuItem> items = menu.Items.OfType<MenuItem>().ToList();
        Assert.Equal(["Refresh", "Recommend", "Taste", "Settings", "Sign Out"], items.Select(x => x.Header));
        Assert.All(items, x => Assert.True(x.IsEffectivelyEnabled));

        test.Resumes(test.SignIn(new OwnedGame { AppId = 2, Name = "Beta" }));
        Choose(items[0]);
        Assert.Equal(["Beta"], library.Games.Select(x => x.Name));

        Choose(items[4]);
        menu.Hide();
        Dispatcher.UIThread.RunJobs();
        Assert.False(((IMainViewModel)window.DataContext!).IsSignedIn);
        Assert.False(account.IsEffectivelyVisible);
        Assert.Equal("Curator", Find<TextBlock>("BreadcrumbText").Text);
        window.Close();
    }

    [AvaloniaFact]
    public void TheSettingsScreenTogglesWhichTabAGameOpensOn()
    {
        Open();
        ChooseFromAccount("SettingsItem");

        Assert.Equal("Curator > Settings", Find<TextBlock>("BreadcrumbText").Text);
        Assert.False(Games().IsEffectivelyVisible);
        ToggleSwitch toggle = Find<LibraryView>("Lists").FindControl<SettingsView>("SettingsPage")!.FindControl<ToggleSwitch>("OpensOnDetailsToggle")!;
        Assert.True(toggle.IsEffectivelyVisible);
        Assert.False(toggle.IsChecked);

        Click(toggle);

        Assert.True(library.OpensOnDetails);
        Assert.True(test.Preferences.OpensOnDetails);
        Click(Find<Button>("BackButton"));
        Assert.True(Games().IsEffectivelyVisible);
        Assert.False(toggle.IsEffectivelyVisible);
        library.Games[0].OpenCommand.Execute(null);
        Dispatcher.UIThread.RunJobs();
        Assert.True(library.Details!.IsDetailsShown);
        Assert.Contains("active", Find<LibraryView>("Lists").FindControl<DetailsView>("DetailsPage")!.FindControl<Button>("DetailsTab")!.Classes);

        ChooseFromAccount("SettingsItem");
        Click(toggle);

        Assert.False(library.OpensOnDetails);
        window.Close();
    }

    [AvaloniaFact]
    public void TheOnlyButtonOfACardIsTheOneThatOpensTheGame()
    {
        Open();

        foreach (GameOwnership ownership in new[] { GameOwnership.Owned, GameOwnership.Backburner })
        {
            Show(ownership);
            List<Button> buttons = Games().GetVisualDescendants().OfType<CardGrid>().Single().GetVisualDescendants().OfType<Button>().ToList();

            Assert.NotEmpty(buttons);
            Assert.All(buttons, x => Assert.Contains("card", x.Classes));
        }

        window.Close();
    }

    [AvaloniaFact]
    public void TagButtonsFilterTheList()
    {
        Open();
        Expand(Find<FilterPanelView>("Filters"), "TagSection");

        Button include = Sidebar<ListBox>("TagList").GetVisualDescendants().OfType<Button>()
            .First(x => x.Classes.Contains("include") && x.DataContext is ITagChoice { Name: "Action" });
        Click(include);

        Assert.Equal(["Alpha"], library.Games.Select(x => x.Name));
        Assert.True(Find<ViewBarView>("ViewBar").FindControl<Button>("ResetViewButton")!.IsEffectivelyEnabled);
        window.Close();
    }

    [AvaloniaFact]
    public void CardsCarryABadgeForEachTraitOfTheirGame()
    {
        test.Trait(2, GameTraits.SinglePlayer | GameTraits.CoOp);
        Open();

        Show(GameOwnership.Backburner);
        Assert.Equal(["SINGLEPLAYER", "COOPERATIVE"], Badges());

        test.Trait(2, GameTraits.Multiplayer | GameTraits.Adult);
        window.KeyPressQwerty(PhysicalKey.F5, RawInputModifiers.None);
        Dispatcher.UIThread.RunJobs();
        Assert.Equal(["MULTIPLAYER", "ADULT"], Badges());
        window.Close();
    }

    [AvaloniaFact]
    public void TraitButtonsFilterTheListAndAreCountedWhenCollapsed()
    {
        test.Trait(1, GameTraits.SinglePlayer);
        Open();
        Expand(Find<FilterPanelView>("Filters"), "TypeSection");
        ItemsControl traits = Sidebar<ItemsControl>("TraitList");
        Assert.True(traits.IsEffectivelyVisible);
        Assert.Equal(["Singleplayer", "Multiplayer", "Cooperative", "Adult"], Texts(traits).Where(x => x is not ("+" or "−" or null)));

        Click(traits.GetVisualDescendants().OfType<Button>()
            .Single(x => x.Classes.Contains("include") && x.DataContext is ITagChoice { Name: "Singleplayer" }));

        Assert.Equal(["Alpha"], library.Games.Select(x => x.Name));
        Click(Find<Button>("HideFiltersButton"));
        Assert.Equal(["2"], Texts(Find<Border>("ChosenFiltersBadge")));

        Click(Find<Button>("ShowFiltersButton"));
        Click(Find<ViewBarView>("ViewBar").FindControl<Button>("ResetViewButton")!);
        Assert.Equal(GameTraits.None, library.Traits.Included);
        Assert.Equal(GameOwnership.Owned, library.Ownership.Included);
        Assert.Equal(81, library.Games.Count);
        window.Close();
    }

    [AvaloniaFact]
    public void TheFiltersAreInSectionsThatSayWhatIsChosenAndOnlyOwnershipStartsOpen()
    {
        Open();
        FilterPanelView filters = Find<FilterPanelView>("Filters");
        List<Expander> sections = filters.GetVisualDescendants().OfType<Expander>().ToList();

        Assert.Equal(["SortSection", "StatusSection", "TrackingSection", "TypeSection", "AppraisalSection", "RatingSection", "ReviewCountSection", "ReleaseSection", "PriceSection", "DiscountSection", "CustomTagSection", "TagSection", "DescriptorSection"], sections.Select(x => x.Name));
        Assert.Equal([false, true, false, false, false, false, false, false, false, false, false, false, false], sections.Select(x => x.IsExpanded));
        Assert.Equal(0, filters.FindControl<ListBox>("TagList")!.Bounds.Height);

        library.Release.Choose(new() { Period = ReleasePeriod.Upcoming });
        Dispatcher.UIThread.RunJobs();

        TextBlock summary = sections[7].GetVisualDescendants().OfType<TextBlock>().Single(x => x.Text == "Upcoming");
        Assert.True(summary.IsEffectivelyVisible);
        Assert.True(summary.Bounds.Width > 0);
        window.Close();
    }

    [AvaloniaFact]
    public void TheSortSectionOrdersTheListAndIsLeftOutOfTheRecommendationScreen()
    {
        Open();
        Show(GameOwnership.Backburner);
        Click(Ownership("include", "Owned"));
        FilterPanelView filters = Find<FilterPanelView>("Filters");
        Expand(filters, "SortSection");
        ItemsControl list = filters.FindControl<ItemsControl>("SortList")!;
        List<Button> choices = list.GetVisualDescendants().OfType<Button>().ToList();
        Assert.Equal(["Appraisal", "Tracking", "Rating", "Discount", "Last Played", "Playtime", "Size On Disk", "Release Date", "Alphabetical", "Random"], choices.Select(x => (string?)x.Content));
        Assert.NotEqual("Beta", library.Games[1].Name);

        Click(choices[5]);

        Assert.Equal(["Alpha", "Beta", "Filler 01"], library.Games.Take(3).Select(x => x.Name));
        Assert.Contains("active", choices[5].Classes);

        Recommend();
        Assert.False(filters.FindControl<Expander>("SortSection")!.IsEffectivelyVisible);
        window.Close();
    }

    [AvaloniaFact]
    public void RatingShortcutsAndTypedBoundsFilterTheList()
    {
        Open();
        Show(GameOwnership.Backburner);
        FilterPanelView filters = Find<FilterPanelView>("Filters");
        Expand(filters, "RatingSection");
        List<Button> chips = filters.FindControl<ItemsControl>("RatingShortcuts")!.GetVisualDescendants().OfType<Button>().ToList();
        Assert.Equal(["60%+", "70%+", "80%+", "90%+"], chips.Select(x => x.Content));
        Click(chips[3]);

        Assert.Equal(["Beta"], library.Games.Select(x => x.Name));
        Assert.Contains("active", chips[3].Classes);
        TextBox minimum = filters.FindControl<TextBox>("RatingMinimumBox")!;
        Assert.Equal("90", minimum.Text);
        TextBox maximum = filters.FindControl<TextBox>("RatingMaximumBox")!;

        minimum.Text = string.Empty;
        maximum.Text = "50";
        Dispatcher.UIThread.RunJobs();

        Assert.Empty(library.Games);
        Assert.DoesNotContain("active", chips[3].Classes);

        maximum.Text = "lots";
        Dispatcher.UIThread.RunJobs();

        Assert.Equal("lots", maximum.Text);
        Assert.Contains("invalid", maximum.Classes);
        Assert.Equal(["Beta"], library.Games.Select(x => x.Name));
        window.Close();
    }

    [AvaloniaFact]
    public void ClearUnderRunAppearsOnceRecommendationsHaveRunAndForgetsThem()
    {
        Open();
        Recommend();
        Button run = Find<Button>("RunButton");
        Button clear = Find<Button>("ClearButton");
        Assert.False(clear.IsEffectivelyVisible);

        Click(run);

        Assert.True(clear.IsEffectivelyVisible);
        Assert.Equal("Clear", clear.Content);
        Assert.True(run.TranslatePoint(new(0, run.Bounds.Height), window)!.Value.Y <= clear.TranslatePoint(default, window)!.Value.Y);
        Assert.True(library.Recommendations.HasSearched);

        Click(clear);

        Assert.False(clear.IsEffectivelyVisible);
        Assert.False(library.Recommendations.HasSearched);
        Assert.Empty(library.Recommendations.Page.Cards);
        Assert.True(run.IsEffectivelyVisible);
        window.Close();
    }

    [AvaloniaFact]
    public void TheRecommendationSidebarHasTheRangeSectionsWithShortcutsAndTypedBounds()
    {
        Open();
        Recommend();
        RecommendationFiltersView filters = Find<RecommendationFiltersView>("RecommendationFilters");
        IRecommendationFilters chosen = library.Recommendations.Filters;

        Expand(filters, "RatingSection");
        Expand(filters, "ReviewCountSection");
        Expand(filters, "ReleaseSection");
        Expand(filters, "PriceSection");
        Expand(filters, "DiscountSection");
        Assert.Equal(["60%+", "70%+", "80%+", "90%+"], Texts(filters.FindControl<ItemsControl>("RatingShortcuts")!));
        Assert.Equal(["10+", "100+", "1k+", "10k+"], Texts(filters.FindControl<ItemsControl>("ReviewCountShortcuts")!));
        Assert.Equal(["This Year", "This Month", "This Week"], Texts(filters.FindControl<ItemsControl>("ReleaseShortcuts")!));
        Assert.Equal(["Under $10", "Under $20", "Under $40", "Under $60", "Over $10", "Over $20", "Over $40", "Over $60"], Texts(filters.FindControl<ItemsControl>("PriceShortcuts")!));

        Assert.Equal(["20%+", "40%+", "60%+", "80%+"], Texts(filters.FindControl<ItemsControl>("DiscountShortcuts")!));

        Click(filters.FindControl<ItemsControl>("ReviewCountShortcuts")!.GetVisualDescendants().OfType<Button>().ElementAt(2));
        filters.FindControl<TextBox>("PriceMaximumBox")!.Text = "20";
        Dispatcher.UIThread.RunJobs();
        filters.FindControl<TextBox>("RatingMinimumBox")!.Text = "lots";
        Dispatcher.UIThread.RunJobs();

        Assert.Equal(1000, chosen.ReviewCount.Value.Minimum);
        Assert.Equal(20, chosen.Price.Value.Maximum);
        Assert.Null(chosen.Rating.Value.Minimum);
        Assert.Contains("invalid", filters.FindControl<TextBox>("RatingMinimumBox")!.Classes);
        Assert.Equal(2, library.ChosenFilterCount);

        Click(Find<Button>("BackButton"));

        Assert.False(library.Rating.IsActive);
        Assert.False(library.ReviewCount.IsActive);
        Assert.False(library.Price.IsActive);
        window.Close();
    }

    [AvaloniaFact]
    public void ReviewCountShortcutsAndTypedBoundsFilterTheList()
    {
        Open();
        Show(GameOwnership.Backburner);
        FilterPanelView filters = Find<FilterPanelView>("Filters");
        Expand(filters, "ReviewCountSection");
        List<Button> chips = filters.FindControl<ItemsControl>("ReviewCountShortcuts")!.GetVisualDescendants().OfType<Button>().ToList();
        Assert.Equal(["10+", "100+", "1k+", "10k+"], chips.Select(x => x.Content));
        TextBox minimum = filters.FindControl<TextBox>("ReviewCountMinimumBox")!;
        TextBox maximum = filters.FindControl<TextBox>("ReviewCountMaximumBox")!;
        Assert.Equal(["Beta"], library.Games.Select(x => x.Name));

        Click(chips[2]);

        Assert.Empty(library.Games);
        Assert.Contains("active", chips[2].Classes);
        Assert.Equal("1000", minimum.Text);

        minimum.Text = "1k";
        Dispatcher.UIThread.RunJobs();
        maximum.Text = "lots";
        Dispatcher.UIThread.RunJobs();

        Assert.Contains("invalid", maximum.Classes);
        Assert.DoesNotContain("invalid", minimum.Classes);
        Assert.Contains("active", chips[2].Classes);

        minimum.Text = "100";
        Dispatcher.UIThread.RunJobs();

        Assert.Equal(["Beta"], library.Games.Select(x => x.Name));
        Assert.Contains("active", chips[1].Classes);
        window.Close();
    }

    [AvaloniaFact]
    public void TheAppraisalListsAndDatePickersChooseTheirBounds()
    {
        Open();
        FilterPanelView filters = Find<FilterPanelView>("Filters");
        Expand(filters, "AppraisalSection");
        ComboBox minimum = filters.FindControl<ComboBox>("AppraisalMinimumBox")!;
        ComboBox maximum = filters.FindControl<ComboBox>("AppraisalMaximumBox")!;
        Assert.Equal(0, minimum.SelectedIndex);
        Assert.Equal(0, maximum.SelectedIndex);
        Assert.False(library.Appraisals.IsActive);

        minimum.SelectedIndex = (int)Appraisal.Love;
        Dispatcher.UIThread.RunJobs();
        Assert.Equal(new AppraisalRange { Minimum = Appraisal.Love }, library.Appraisals.Value);

        Click(filters.FindControl<ItemsControl>("AppraisalShortcuts")!.GetVisualDescendants().OfType<Button>().Single(x => x.Content is "Hate"));
        Assert.Equal((int)Appraisal.Hate, minimum.SelectedIndex);
        Assert.Equal((int)Appraisal.Hate, maximum.SelectedIndex);

        Expand(filters, "ReleaseSection");
        CalendarDatePicker from = filters.FindControl<CalendarDatePicker>("ReleaseFromPicker")!;
        CalendarDatePicker to = filters.FindControl<CalendarDatePicker>("ReleaseToPicker")!;
        from.SelectedDate = new DateTime(2020, 1, 2);
        to.SelectedDate = new DateTime(2020, 3, 4);
        Dispatcher.UIThread.RunJobs();
        Assert.Equal(new ReleaseWindow { From = new(2020, 1, 2), To = new(2020, 3, 4) }, library.Release.Value);

        library.ClearFilters();
        Dispatcher.UIThread.RunJobs();

        Assert.Null(from.SelectedDate);
        Assert.Null(to.SelectedDate);
        Assert.Equal(0, minimum.SelectedIndex);
        Assert.False(library.HasChosenFilters);
        window.Close();
    }

    [AvaloniaFact]
    public void TheDefaultViewButtonMakesTheSelectedViewTheDefaultAndTheMenuMarksIt()
    {
        Open();
        ViewBarView bar = Find<ViewBarView>("ViewBar");
        ViewPromptView prompt = window.FindControl<LibraryView>("Lists")!.FindControl<ViewPromptView>("Prompt")!;
        Button makeDefault = bar.FindControl<Button>("DefaultViewButton")!;
        List<string> Marked(List<MenuItem> items)
            => [.. items.Where(x => x.GetVisualDescendants().OfType<Avalonia.Controls.Shapes.Path>().Any(y => y.Name == "DefaultViewMark" && y.IsEffectivelyVisible)).Select(x => ((IViewChoice)x.DataContext!).Name)];

        Assert.False(makeDefault.IsEffectivelyEnabled);
        Assert.Equal(["Default"], Marked(OpenViews(bar)));
        Press(PhysicalKey.Escape);

        Click(bar.FindControl<Button>("SaveAsViewButton")!);
        window.KeyTextInput("mine");
        Press(PhysicalKey.Enter);
        Assert.False(prompt.IsEffectivelyVisible);
        Assert.True(makeDefault.IsEffectivelyEnabled);

        Click(makeDefault);

        Assert.False(makeDefault.IsEffectivelyEnabled);
        Assert.Equal("mine", library.Views.StartName);
        Assert.Equal(["mine"], Marked(OpenViews(bar)));
        Press(PhysicalKey.Escape);
        window.Close();
    }

    [AvaloniaFact]
    public void TheViewMenuAlwaysOffersEveryViewAndTicksOnlyTheSelectedOne()
    {
        Open();
        ViewBarView bar = Find<ViewBarView>("ViewBar");
        TextBlock name = bar.FindControl<TextBlock>("ViewNameText")!;
        ViewPromptView prompt = window.FindControl<LibraryView>("Lists")!.FindControl<ViewPromptView>("Prompt")!;
        List<string> Ticked(List<MenuItem> items)
            => [.. items.Where(x => x.GetVisualDescendants().OfType<TextBlock>().Any(y => y.Text == "✓" && y.IsEffectivelyVisible)).Select(x => ((IViewChoice)x.DataContext!).Name)];

        Assert.Equal(["Default"], Ticked(OpenViews(bar)));
        Press(PhysicalKey.Escape);

        foreach (string view in new[] { "first", "second", "third" })
        {
            Click(bar.FindControl<Button>("SaveAsViewButton")!);
            window.KeyTextInput(view);
            Press(PhysicalKey.Enter);
            Assert.False(prompt.IsEffectivelyVisible);
            Assert.Equal(view, name.Text);

            List<MenuItem> items = OpenViews(bar);
            Assert.Equal(view, Assert.Single(Ticked(items)));
            Press(PhysicalKey.Escape);
        }

        List<MenuItem> all = OpenViews(bar);
        Assert.Equal(["Default", "first", "second", "third"], all.Select(x => ((IViewChoice)x.DataContext!).Name));
        Click(all[1]);
        Assert.Equal("first", name.Text);
        List<MenuItem> after = OpenViews(bar);
        Assert.Equal(["first"], Ticked(after));
        Click(after[0]);
        Assert.Equal(["Default"], Ticked(OpenViews(bar)));
        Press(PhysicalKey.Escape);
        window.Close();
    }

    [AvaloniaFact]
    public void ViewsAreSavedRenamedAndDeletedFromTheTopOfTheSidebar()
    {
        Open();
        ViewBarView bar = Find<ViewBarView>("ViewBar");
        TextBlock name = bar.FindControl<TextBlock>("ViewNameText")!;
        TextBlock mark = bar.FindControl<TextBlock>("ViewChangedMark")!;
        Button save = bar.FindControl<Button>("SaveViewButton")!;
        Button reset = bar.FindControl<Button>("ResetViewButton")!;
        Button rename = bar.FindControl<Button>("RenameViewButton")!;
        Button delete = bar.FindControl<Button>("DeleteViewButton")!;
        Button makeDefault = bar.FindControl<Button>("DefaultViewButton")!;
        ViewPromptView prompt = window.FindControl<LibraryView>("Lists")!.FindControl<ViewPromptView>("Prompt")!;
        Assert.True(bar.TranslatePoint(default, window)!.Value.Y < Find<FilterPanelView>("Filters").TranslatePoint(default, window)!.Value.Y);
        Assert.Equal("Default", name.Text);
        Assert.False(mark.IsEffectivelyVisible);
        Assert.False(save.IsEffectivelyEnabled);
        Assert.False(reset.IsEffectivelyEnabled);
        Assert.False(rename.IsEffectivelyEnabled);
        Assert.False(delete.IsEffectivelyEnabled);

        // The six buttons share the width of the dropdown above them equally.
        Button[] buttons = [bar.FindControl<Button>("SaveAsViewButton")!, save, reset, makeDefault, rename, delete];
        Button dropdown = bar.FindControl<Button>("ViewButton")!;
        double Left(Control control)
            => control.TranslatePoint(default, bar)!.Value.X;
        Assert.True(buttons[0].Bounds.Width > 30);
        Assert.All(buttons, x => Assert.Equal(buttons[0].Bounds.Width, x.Bounds.Width));
        Assert.Equal(Left(dropdown), Left(buttons[0]));
        Assert.Equal(Left(dropdown) + dropdown.Bounds.Width, Left(delete) + delete.Bounds.Width);

        Expand(Find<FilterPanelView>("Filters"), "TagSection");
        Click(Sidebar<ListBox>("TagList").GetVisualDescendants().OfType<Button>()
            .First(x => x.Classes.Contains("include") && x.DataContext is ITagChoice { Name: "Action" }));
        Assert.True(mark.IsEffectivelyVisible);
        Assert.True(save.IsEffectivelyEnabled);
        Click(reset);
        Assert.False(mark.IsEffectivelyVisible);
        Assert.Empty(library.Tags.Included);
        Assert.False(reset.IsEffectivelyEnabled);
        Click(Sidebar<ListBox>("TagList").GetVisualDescendants().OfType<Button>()
            .First(x => x.Classes.Contains("include") && x.DataContext is ITagChoice { Name: "Action" }));

        Click(bar.FindControl<Button>("SaveAsViewButton")!);
        Assert.True(prompt.IsEffectivelyVisible);
        TextBox box = prompt.FindControl<TextBox>("PromptNameBox")!;
        Assert.True(box.IsFocused);
        window.KeyTextInput("my_view");
        Press(PhysicalKey.Enter);

        Assert.False(prompt.IsEffectivelyVisible);
        Assert.Equal("my_view", name.Text);
        Assert.False(mark.IsEffectivelyVisible);
        Assert.True(rename.IsEffectivelyEnabled);

        // The menu offers both, and choosing one filters by it.
        List<MenuItem> items = OpenViews(bar);
        Assert.Equal(["Default", "my_view"], items.Select(x => ((IViewChoice)x.DataContext!).Name));
        Assert.All(items, x => Assert.Contains(((IViewChoice)x.DataContext!).Name, Texts(x)));
        Click(items[0]);
        Assert.Equal("Default", name.Text);
        Assert.Empty(library.Tags.Included);
        Click(OpenViews(bar)[1]);
        Assert.Equal([1], library.Tags.Included);

        Click(rename);
        Assert.Equal("my_view", box.Text);
        Assert.Equal("my_view", box.SelectedText);
        window.KeyTextInput("Other");
        Press(PhysicalKey.Enter);
        Assert.Equal("Other", name.Text);

        // A confirmation starts on Cancel.
        Click(delete);
        Assert.False(box.IsEffectivelyVisible);
        Assert.True(prompt.FindControl<Button>("PromptCancelButton")!.IsFocused);
        Press(PhysicalKey.Enter);
        Assert.False(prompt.IsEffectivelyVisible);
        Assert.Equal("Other", name.Text);

        library.Traits.Choices[0].ExcludeCommand.Execute(null);
        Dispatcher.UIThread.RunJobs();
        Click(save);
        Press(PhysicalKey.Escape);
        Assert.False(prompt.IsEffectivelyVisible);
        Assert.True(mark.IsEffectivelyVisible);
        Click(save);
        Click(prompt.FindControl<Button>("PromptConfirmButton")!);
        Assert.False(mark.IsEffectivelyVisible);

        Click(delete);
        Click(prompt.FindControl<Button>("PromptConfirmButton")!);
        Assert.Equal("Default", name.Text);
        Assert.Empty(library.Tags.Included);
        Assert.False(delete.IsEffectivelyEnabled);
        test.ViewStore.Verify(x => x.Save("user", It.IsAny<SavedViews>(), It.IsAny<CancellationToken>()), Times.Exactly(4));
        window.Close();
    }

    [AvaloniaFact]
    public void ThePromptKeepsThePointerFromWhatIsBehindIt()
    {
        Open();
        Button card = Cards().First();
        Point place = card.TranslatePoint(new(20, 20), window)!.Value;
        Click(Find<ViewBarView>("ViewBar").FindControl<Button>("SaveAsViewButton")!);

        window.MouseDown(place, MouseButton.Left);
        window.MouseUp(place, MouseButton.Left);
        Dispatcher.UIThread.RunJobs();

        Assert.Null(library.Details);
        Assert.NotNull(library.Views.Prompt);
        window.Close();
    }

    [AvaloniaFact]
    public void SavedDefaultsFilterTheListFromTheStartAndShowInTheSidebarOnceCollapsed()
    {
        test.Defaults = new() { IncludedOwnership = GameOwnership.Owned, IncludedTags = [new() { Id = 1, Name = "Action" }] };

        Open();

        Assert.Equal(["Alpha"], library.Games.Select(x => x.Name));
        Click(Find<Button>("HideFiltersButton"));
        Assert.Equal(["2"], Texts(Find<Border>("ChosenFiltersBadge")));
        window.Close();
    }

    [AvaloniaFact]
    public void TheFilterSidebarStartsOpenAndCollapsesAndOpens()
    {
        test.Defaults = new();
        test.Found(1, 1);
        Open();
        Border sidebar = Find<Border>("FilterSidebar");
        double list = Games().Bounds.Width;
        Assert.True(Find<FilterPanelView>("Filters").IsEffectivelyVisible);
        Assert.False(Find<Button>("ShowFiltersButton").IsEffectivelyVisible);
        Assert.Equal(220, sidebar.Bounds.Width);

        Click(Find<Button>("HideFiltersButton"));

        Assert.False(Find<FilterPanelView>("Filters").IsEffectivelyVisible);
        Assert.True(Find<Button>("ShowFiltersButton").IsEffectivelyVisible);
        Assert.False(Find<Border>("ChosenFiltersBadge").IsEffectivelyVisible);
        Assert.InRange(sidebar.Bounds.Width, 1, 40);
        Assert.True(Games().Bounds.Width > list);

        library.Show(GameOwnership.Owned);
        library.Tags.Choices.Single(x => x.Name == "Action").IncludeCommand.Execute(null);
        library.Tags.Choices.Single(x => x.Name == "Horror").ExcludeCommand.Execute(null);
        Dispatcher.UIThread.RunJobs();

        Border badge = Find<Border>("ChosenFiltersBadge");
        Assert.True(badge.IsEffectivelyVisible);
        Assert.Equal(["3"], Texts(badge));
        Assert.Equal(["Alpha"], library.Games.Select(x => x.Name));

        Click(Find<Button>("ShowFiltersButton"));

        Assert.True(Find<FilterPanelView>("Filters").IsEffectivelyVisible);
        Assert.Equal(220, sidebar.Bounds.Width);
        Assert.Equal(list, Games().Bounds.Width);
        window.Close();
    }

    [AvaloniaFact]
    public void TheSidebarIsResizedByDraggingItsRightEdgeWithinLimits()
    {
        Open();
        Border sidebar = Find<Border>("FilterSidebar");
        Thumb grip = Find<Thumb>("SidebarGrip");
        double list = Games().Bounds.Width;

        Drag(grip, 100);

        Assert.Equal(322, sidebar.Bounds.Width);
        Assert.Equal(list - 102, Games().Bounds.Width);
        Assert.Equal(sidebar.Bounds.Width, grip.TranslatePoint(default, window)!.Value.X - sidebar.TranslatePoint(default, window)!.Value.X);

        // The view buttons go on sharing the width equally, whatever it is dragged to.
        Drag(grip, 7);
        Assert.Equal(328, sidebar.Bounds.Width);
        Assert.Single(ViewButtonWidths());

        Drag(grip, 600);
        Assert.Equal(478, sidebar.Bounds.Width);
        Assert.Single(ViewButtonWidths());
        Drag(grip, -400);
        Assert.Equal(190, sidebar.Bounds.Width);
        Assert.Single(ViewButtonWidths());

        Drag(grip, 112);
        Click(Find<Button>("HideFiltersButton"));
        Assert.False(grip.IsEffectivelyVisible);
        Assert.InRange(sidebar.Bounds.Width, 1, 40);

        Click(Find<Button>("ShowFiltersButton"));
        Assert.True(grip.IsEffectivelyVisible);
        Assert.Equal(304, sidebar.Bounds.Width);
        window.Close();
    }

    [AvaloniaFact]
    public void AStretchedButtonAtTheFootOfTheSidebarCollapsesIt()
    {
        window.Height = 600;
        Open();
        Border sidebar = Find<Border>("FilterSidebar");
        Button collapse = Find<Button>("HideFiltersButton");
        Button views = Find<ViewBarView>("ViewBar").FindControl<Button>("ViewButton")!;
        Rect Area(Control control)
            => new(control.TranslatePoint(default, sidebar)!.Value, control.Bounds.Size);

        Assert.Equal("Collapse", collapse.Content);
        Assert.Equal(Area(views).Left, Area(collapse).Left);
        Assert.Equal(Area(views).Width, Area(collapse).Width);
        Assert.Equal(sidebar.Bounds.Height - 8, Area(collapse).Bottom);
        Assert.True(Area(Find<FilterPanelView>("Filters")).Bottom <= Area(collapse).Top);
        TextBlock label = collapse.GetVisualDescendants().OfType<TextBlock>().Single();
        Assert.Equal(Area(collapse).Center.X, Area(label).Center.X, 1.0);

        // The sections scroll above it, however far they reach.
        Expand(Find<FilterPanelView>("Filters"), "TagSection");
        Assert.Equal(sidebar.Bounds.Height - 8, Area(collapse).Bottom);

        Click(collapse);

        Assert.False(collapse.IsEffectivelyVisible);
        Assert.True(Find<Button>("ShowFiltersButton").IsEffectivelyVisible);
        window.Close();
    }

    [AvaloniaFact]
    public void TheNameSearchIsInTheSidebarBetweenTheViewsAndTheSections()
    {
        Open();
        Border sidebar = Find<Border>("FilterSidebar");
        TextBox search = Find<TextBox>("FilterBox");
        double Top(Control control)
            => control.TranslatePoint(default, window)!.Value.Y;
        Assert.Contains(search, sidebar.GetVisualDescendants());
        Assert.True(Top(search) >= Top(Find<ViewBarView>("ViewBar")) + Find<ViewBarView>("ViewBar").Bounds.Height);
        Assert.True(Top(Find<FilterPanelView>("Filters")) >= Top(search) + search.Bounds.Height);

        Click(search);
        window.KeyTextInput("Alpha");
        Dispatcher.UIThread.RunJobs();
        Assert.Equal("Alpha", library.NameFilter);

        // Collapsed, the strip still says that something is filtered by.
        Click(Find<Button>("HideFiltersButton"));
        Assert.False(search.IsEffectivelyVisible);
        Assert.True(Find<Border>("ChosenFiltersBadge").IsEffectivelyVisible);

        // Resetting the view leaves the name, which no view keeps.
        Click(Find<Button>("ShowFiltersButton"));
        Assert.False(Find<ViewBarView>("ViewBar").FindControl<Button>("ResetViewButton")!.IsEffectivelyEnabled);
        Assert.Equal("Alpha", search.Text);
        window.Close();
    }

    [AvaloniaFact]
    public void ListsAreGridsThatLoadFourRowsAndTwoMoreAsTheSecondToLastComesIntoSight()
    {
        window.Height = 500;
        Open();
        CardGrid grid = Grid();
        int columns = grid.ColumnCount;
        List<Control> cards = grid.Children.ToList();

        Assert.True(columns > 1);
        Assert.Equal(columns * 4, cards.Count);
        Assert.Equal(81, library.Games.Count);
        Assert.Equal(cards[0].Bounds.Y, cards[1].Bounds.Y);
        Assert.True(cards[1].Bounds.X >= cards[0].Bounds.Right);

        // Just short of the third of the four rows coming into sight, and then just into it.
        double third = cards[columns * 2].Bounds.Y - Scroller().Viewport.Height;
        ScrollTo(third - 10);
        Assert.Equal(columns * 4, grid.Children.Count);
        ScrollTo(third + 10);

        Assert.Equal(columns * 6, grid.Children.Count);
        Assert.Same(cards[0], grid.Children[0]);
        Assert.Equal(third + 10, Scroller().Offset.Y, 1.0);

        // To the very end, however many times it takes.
        for (int i = 0; i < 20; i++)
        {
            ScrollTo(Scroller().Extent.Height);
        }

        Assert.Equal(81, grid.Children.Count);
        Assert.Contains(Texts(Games()), x => x == "Filler 79");

        // Another list is read from its start.
        Show(GameOwnership.Backburner);
        Show(GameOwnership.Owned);
        Assert.Equal(0, Scroller().Offset.Y);
        Assert.Equal(columns * 4, Grid().Children.Count);
        window.Close();
    }

    [AvaloniaFact]
    public void TheDetailsSwitchTurnsTheGridIntoPostersAndBack()
    {
        window.Height = 500;
        Open();
        int detailed = Grid().ColumnCount;
        ToggleSwitch toggle = Find<ToggleSwitch>("DetailToggle");
        Assert.True(toggle.IsEffectivelyVisible);
        Assert.True(toggle.IsChecked);
        ScrollTo(600);

        Click(toggle);

        Assert.False(library.IsDetailed);
        Assert.Equal(0, Scroller().Offset.Y);
        Assert.All(library.Page.Cards, x => Assert.True(x.IsPoster));

        Assert.Equal(Grid().ColumnCount * 4, library.Page.Cards.Count);
        Assert.DoesNotContain(Cards(), x => x.IsEffectivelyVisible);

        Click(CardButtons().First(x => x.IsEffectivelyVisible));
        Assert.NotNull(library.Details);
        library.CloseDetailsCommand.Execute(null);
        Dispatcher.UIThread.RunJobs();

        Click(toggle);

        Assert.True(library.IsDetailed);
        Assert.Equal(detailed, Grid().ColumnCount);
        Assert.Equal(detailed * 4, library.Page.Cards.Count);
        Assert.DoesNotContain(CardButtons(), x => x.Name == "PosterButton" && x.IsEffectivelyVisible);
        window.Close();
    }

    [AvaloniaFact]
    public void ATallWindowLoadsRowsUntilTheSecondToLastIsBelowIt()
    {
        window.Height = 2400;
        Open();
        CardGrid grid = Grid();

        Assert.True(grid.Children.Count > grid.ColumnCount * 4);
        Assert.True(grid.Children.Count < 81);
        Assert.True(grid.SecondToLastRowTop >= Scroller().Viewport.Height);
        window.Close();
    }

    [AvaloniaFact]
    public void AWiderWindowStillHasFourFullRows()
    {
        window.Height = 500;
        Open();
        int narrow = Grid().ColumnCount;

        window.Width += 700;
        Dispatcher.UIThread.RunJobs();

        Assert.True(Grid().ColumnCount > narrow);
        Assert.Equal(Grid().ColumnCount * 4, Grid().Children.Count);
        window.Close();
    }

    [AvaloniaFact]
    public void ClickingAGameShowsItsDetailsAndGoingBackKeepsThePlace()
    {
        test.Store.Setup(x => x.GetDetails(It.IsAny<uint>(), It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new StoreGameDetails { Game = new() { AppId = 1, Name = "Alpha" }, ShortDescription = "A fine game" });
        window.Height = 500;
        Open();
        ScrollTo(600);
        int loaded = library.Page.Cards.Count;
        Button card = Cards().First(x =>
        {
            double y = x.TranslatePoint(new(0, x.Bounds.Height / 2), Scroller())!.Value.Y;
            return y > 0 && y < Scroller().Bounds.Height;
        });

        Click(card);

        // Read after the click, which scrolls a card that is partly out of sight into view.
        double offset = Scroller().Offset.Y;
        Assert.NotNull(library.Details);
        DetailsView details = window.FindControl<LibraryView>("Lists")!.FindControl<DetailsView>("DetailsPage")!;
        Assert.True(details.IsEffectivelyVisible);
        Assert.Contains(Texts(details), x => x == "A fine game");
        Assert.False(Games().IsEffectivelyVisible);

        Click(Find<Button>("BackButton"));

        Assert.True(Games().IsEffectivelyVisible);
        Assert.Equal(loaded, library.Page.Cards.Count);
        Assert.True(offset > 0);
        Assert.Equal(offset, Scroller().Offset.Y);
        window.Close();
    }

    [AvaloniaFact]
    public void ASharedGameIsMarkedAndCanStillBeTracked()
    {
        Open();
        Show(TestOwnership.InLibrary);
        test.Resumes(test.SignIn(new OwnedGame { AppId = 1, Name = "Alpha", IsShared = true }));

        window.KeyPressQwerty(PhysicalKey.F5, RawInputModifiers.None);
        Dispatcher.UIThread.RunJobs();

        TextBlock mark = Games().GetVisualDescendants().OfType<TextBlock>().Single(x => x.Text == "SHARED WITH YOU");
        Assert.True(mark.IsEffectivelyVisible);
        Assert.True(mark.Bounds.Width > 0);
        MenuFlyout menu = RightClick(Cards().Single());
        Assert.True(menu.Items.OfType<MenuItem>().Single(x => Equals(x.Header, "Track")).IsVisible);
        menu.Hide();
        window.Close();
    }

    [AvaloniaFact]
    public void F5Refreshes()
    {
        Open();
        test.Resumes(test.SignIn(new OwnedGame { AppId = 2, Name = "Beta" }));

        window.KeyPressQwerty(PhysicalKey.F5, RawInputModifiers.None);
        Dispatcher.UIThread.RunJobs();

        Assert.Equal(["Beta"], library.Games.Select(x => x.Name));
        window.Close();
    }

    [AvaloniaFact]
    public void TheMiddleOfTheTopBarShowsWhatIsBeingLoaded()
    {
        Open();
        DockPanel status = Find<DockPanel>("StatusArea");
        Assert.False(status.IsEffectivelyVisible);
        test.ResumesSlowly();

        window.KeyPressQwerty(PhysicalKey.F5, RawInputModifiers.None);
        Dispatcher.UIThread.RunJobs();

        Assert.True(status.IsEffectivelyVisible);
        Assert.Equal("Refreshing...", Find<TextBlock>("StatusText").Text);
        double middle = status.TranslatePoint(new(status.Bounds.Width / 2, 0), window)!.Value.X;
        Assert.InRange(middle, (window.ClientSize.Width / 2) - 2, (window.ClientSize.Width / 2) + 2);
        Assert.InRange(status.TranslatePoint(default, window)!.Value.Y, 0, 32);
        window.Close();
    }

    [AvaloniaFact]
    public void ARefreshLeavesTheListUsableAndWhereItWasScrolled()
    {
        window.Height = 500;
        Open();
        ScrollTo(600);
        double offset = Scroller().Offset.Y;
        ObservableCollection<IGameCard> cards = library.Page.Cards;
        int loaded = cards.Count;
        OwnedGame[] before = [.. library.Games.Select(x => x.Owned!)];
        TaskCompletionSource<SteamSignIn> steam = test.ResumesSlowly(test.SignIn(before));

        window.KeyPressQwerty(PhysicalKey.F5, RawInputModifiers.None);
        Dispatcher.UIThread.RunJobs();

        Assert.True(Find<TextBlock>("StatusText").IsEffectivelyVisible);
        Assert.All(library.Page.Cards, x => Assert.True(x.Entry.TrackCommand.CanExecute(null)));

        // The last loaded game is gone, so the one after it moves up into its place.
        string last = cards[^1].Entry.Name;
        string next = library.Games[loaded].Name;
        steam.SetResult(test.SignIn([.. before.Where(x => x.Name != last)]));
        Dispatcher.UIThread.RunJobs();

        Assert.Same(cards, library.Page.Cards);
        Assert.Equal(next, cards[^1].Entry.Name);
        Assert.Equal(loaded, Grid().Children.Count);
        Assert.True(offset > 0);
        Assert.InRange(Scroller().Offset.Y, offset - 5, offset + 5);
        window.Close();
    }

    [AvaloniaFact]
    public void RightClickingACardOffersToAppraiseTagTrackDismissAndExpelInSections()
    {
        Open();
        Show(GameOwnership.Backburner);

        MenuFlyout menu = RightClick(Cards().Single());

        Assert.True(menu.IsOpen);
        Assert.Null(library.Details);
        List<MenuItem> items = menu.Items.OfType<MenuItem>().Where(x => x.IsVisible).ToList();
        Assert.Equal(["Appraise", "Tag", "Prioritize", "Track", "Backburn", "Dismiss", "Expel"], items.Select(x => x.Header));
        Assert.All(items, x => Assert.True(x.IsVisible && x.IsEffectivelyEnabled));
        Assert.Equal(
            ["Appraise", "Tag", "-", "Prioritize", "Track", "Backburn", "-", "Dismiss", "Expel"],
            menu.Items.OfType<Control>().Where(x => x.IsVisible).Select(x => x is Separator ? "-" : (string)((MenuItem)x).Header!));
        List<MenuItem> marked = [.. items.Skip(2)];
        List<string?> Ticked()
            => [.. marked.Where(x => x.Icon is TextBlock { IsVisible: true }).Select(x => (string?)x.Header)];

        List<MenuItem> appraisals = OpenSubmenu(items[0]);
        Assert.Equal(["Favorite", "Love", "Like", "Dislike", "Hate", "No Appraisal"], appraisals.Select(x => x.Header));
        Assert.All(appraisals, x => Assert.True(x.IsEffectivelyVisible && x.IsEffectivelyEnabled));
        Assert.Equal(["Backburn"], Ticked());
        Choose(items[2]);
        test.TrackedStore.Verify(x => x.Set("user", 2, Tracking.Priority, It.IsAny<CancellationToken>()), Times.Once);
        Assert.Equal(["Prioritize"], Ticked());
        Choose(appraisals[1]);

        // Appraising a tracked game untracks it.
        test.AppraisalStore.Verify(x => x.Set("user", 2, Appraisal.Love, It.IsAny<CancellationToken>()));
        test.Account.Verify(x => x.SetWishlisted(test.Web, 2, false, It.IsAny<CancellationToken>()));
        Assert.Empty(Ticked());

        // Only the appraisal the game has is ticked, and an appraised game can be dismissed.
        Assert.Equal(["Love"], appraisals.Where(x => x.Icon is TextBlock { IsVisible: true }).Select(x => x.Header));
        Choose(appraisals[5]);
        Assert.DoesNotContain(appraisals, x => x.Icon is TextBlock { IsVisible: true });
        test.Account.Verify(x => x.SetIgnored(It.IsAny<WebSignIn>(), It.IsAny<uint>(), It.IsAny<bool>(), It.IsAny<CancellationToken>()), Times.Never);
        Choose(items[5]);
        test.Account.Verify(x => x.SetIgnored(test.Web, 2, true, It.IsAny<CancellationToken>()), Times.Once);
        Assert.Equal(["Dismiss"], Ticked());

        // Tracking a dismissed game brings it back, and choosing what is ticked takes it away.
        Choose(items[2]);
        test.Account.Verify(x => x.SetIgnored(test.Web, 2, false, It.IsAny<CancellationToken>()), Times.Once);
        Assert.Equal(["Prioritize"], Ticked());
        Choose(items[2]);
        test.TrackedStore.Verify(x => x.Set("user", 2, null, It.IsAny<CancellationToken>()));
        Assert.Empty(Ticked());
        Choose(items[3]);
        Assert.Equal(["Track"], Ticked());
        Choose(items[5]);
        Assert.Equal(["Dismiss"], Ticked());
        Choose(items[5]);
        Assert.Empty(Ticked());

        // Expelling is dismissing more, and moves between the two.
        Choose(items[6]);
        Assert.Equal(["Expel"], Ticked());
        Choose(items[5]);
        Assert.Equal(["Dismiss"], Ticked());
        Choose(items[6]);
        Assert.Equal(["Expel"], Ticked());
        Assert.Contains(2u, test.Expelled);
        Choose(items[6]);
        Assert.Empty(Ticked());
        Assert.Empty(test.Expelled);
        Choose(appraisals[4]);
        test.Account.Verify(x => x.SetIgnored(test.Web, 2, true, It.IsAny<CancellationToken>()));
        menu.Hide();
        window.Close();
    }

    [AvaloniaFact]
    public void TheMenuCannotAppraiseWhileTheAppraisalsAreUnread()
    {
        test.AppraisalStore.Setup(x => x.Load("user", It.IsAny<CancellationToken>())).ThrowsAsync(new InvalidDataException("Damaged."));
        Open();

        MenuFlyout menu = RightClick(Cards().First());

        Assert.False(menu.Items.OfType<MenuItem>().Single(x => x.Header is "Appraise").IsEffectivelyEnabled);
        menu.Hide();
        window.Close();
    }

    [AvaloniaFact]
    public void TrackingAnOwnedGameFromTheMenuDoesNotWishlistIt()
    {
        Open();

        MenuFlyout menu = RightClick(Cards().First());

        Assert.True(menu.IsOpen);
        List<MenuItem> levels = menu.Items.OfType<MenuItem>().Where(x => x.Header is "Prioritize" or "Track" or "Backburn").ToList();
        Choose(levels[2]);
        Assert.Equal(["Backburn"], levels.Where(x => x.Icon is TextBlock { IsVisible: true }).Select(x => x.Header));
        test.TrackedStore.Verify(x => x.Set("user", It.IsAny<uint>(), Tracking.Backburner, It.IsAny<CancellationToken>()), Times.Once);
        test.Account.Verify(x => x.SetWishlisted(It.IsAny<WebSignIn>(), It.IsAny<uint>(), It.IsAny<bool>(), It.IsAny<CancellationToken>()), Times.Never);
        test.Account.Verify(x => x.SetIgnored(It.IsAny<WebSignIn>(), It.IsAny<uint>(), It.IsAny<bool>(), It.IsAny<CancellationToken>()), Times.Never);
        menu.Hide();
        window.Close();
    }

    [AvaloniaFact]
    public void CustomTagsAreMadeRenamedAndDeletedInTheFilters()
    {
        Open();
        FilterPanelView filters = Find<FilterPanelView>("Filters");
        Expand(filters, "CustomTagSection");

        Click(filters.FindControl<Button>("NewCustomTagButton")!);
        TypeName("Cozy nights");

        ItemsControl list = filters.FindControl<ItemsControl>("CustomTagList")!;
        Assert.Contains("Cozy nights", Texts(list));

        Click(list.GetVisualDescendants().OfType<Button>().Single(x => x.Classes.Contains("include")));
        Assert.Equal([1], library.CustomTags.Included);
        Assert.Empty(library.Games);

        Button more = list.GetVisualDescendants().OfType<Button>().Single(x => x.Classes.Contains("more"));
        MenuFlyout menu = Assert.IsType<MenuFlyout>(more.Flyout);
        Click(more);
        Choose(menu.Items.OfType<MenuItem>().Single(x => x.Header is "Rename"));
        menu.Hide();
        TypeName("Snug");
        Assert.Contains("Snug", Texts(list));
        Assert.DoesNotContain("Cozy nights", Texts(list));

        more = list.GetVisualDescendants().OfType<Button>().Single(x => x.Classes.Contains("more"));
        menu = Assert.IsType<MenuFlyout>(more.Flyout);
        Click(more);
        Choose(menu.Items.OfType<MenuItem>().Single(x => x.Header is "Delete"));
        menu.Hide();
        Click(Prompt().FindControl<Button>("PromptConfirmButton")!);

        Assert.Empty(library.CustomTags.Choices);
        Assert.Equal(81, library.Games.Count);
        Assert.Null(library.Prompt);
        window.Close();
    }

    [AvaloniaFact]
    public void ACardsMenuGivesItCustomTagsWhichItThenShows()
    {
        test.Store.Setup(x => x.GetDetails(It.IsAny<uint>(), It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new StoreGameDetails { Game = new() { AppId = 1, Name = "Alpha" }, ShortDescription = "A fine game" });
        test.Tag(1, "Later_on");
        Open();
        Button card = Cards().First();
        TextBlock shown = card.GetVisualDescendants().OfType<TextBlock>().Single(x => x.Name == "CardCustomTags");
        Assert.False(shown.IsVisible);
        double height = card.Bounds.Height;

        MenuFlyout menu = RightClick(card);
        MenuItem submenu = menu.Items.OfType<MenuItem>().Single(x => x.Header is "Tag");
        List<MenuItem> items = OpenSubmenu(submenu);
        Assert.Equal(["Later_on", "New tag..."], items.Select(x => ((ICustomTagToggle)x.DataContext!).Name));
        Assert.Equal("Later_on", Texts(items[0]).Single(x => x == "Later_on"));
        Choose(items[0]);
        menu.Hide();
        Dispatcher.UIThread.RunJobs();

        Assert.True(shown.IsVisible);
        Assert.Equal("Later_on", shown.Text);
        Assert.Equal(height, card.Bounds.Height);

        menu = RightClick(card);
        items = OpenSubmenu(menu.Items.OfType<MenuItem>().Single(x => x.Header is "Tag"));
        Assert.True(((ICustomTagToggle)items[0].DataContext!).IsChecked);
        Choose(items[1]);
        menu.Hide();
        Dispatcher.UIThread.RunJobs();
        TypeName("Cozy");

        Assert.Equal("Cozy, Later_on", shown.Text);

        Click(card);
        Dispatcher.UIThread.RunJobs();
        ItemsControl tags = Find<LibraryView>("Lists").GetVisualDescendants().OfType<ItemsControl>().Single(x => x.Name == "DetailsCustomTags");
        Assert.Equal(["Cozy", "Later_on"], Texts(tags));
        window.Close();
    }

    [AvaloniaFact]
    public void TheMenuKeyOpensTheMenuOfAFocusedCard()
    {
        Open();
        Button card = Cards().First();
        card.Focus(NavigationMethod.Tab);
        Dispatcher.UIThread.RunJobs();

        window.KeyPressQwerty(PhysicalKey.ContextMenu, RawInputModifiers.None);
        window.KeyReleaseQwerty(PhysicalKey.ContextMenu, RawInputModifiers.None);
        Dispatcher.UIThread.RunJobs();

        MenuFlyout menu = Assert.IsType<MenuFlyout>(card.FindAncestorOfType<Border>()!.ContextFlyout);
        Assert.True(menu.IsOpen);
        Assert.Null(library.Details);
        menu.Hide();
        window.Close();
    }

    private ViewPromptView Prompt()
    {
        Dispatcher.UIThread.RunJobs();
        return window.FindControl<LibraryView>("Lists")!.FindControl<ViewPromptView>("Prompt")!;
    }

    // Types into the prompt's name box, which should have the keyboard, and goes ahead with Enter.
    private void TypeName(string name)
    {
        TextBox box = Prompt().FindControl<TextBox>("PromptNameBox")!;
        Assert.True(box.IsEffectivelyVisible);
        Assert.True(box.IsFocused);
        box.SelectAll();
        window.KeyTextInput(name);
        Press(PhysicalKey.Enter);
        Assert.Null(library.Prompt);
    }

    private List<MenuItem> OpenSubmenu(MenuItem submenu)
    {
        Dispatcher.UIThread.RunJobs();
        submenu.IsSubMenuOpen = true;
        Dispatcher.UIThread.RunJobs();
        return Enumerable.Range(0, submenu.ItemCount).Select(x => Assert.IsType<MenuItem>(submenu.ContainerFromIndex(x))).ToList();
    }

    private List<MenuItem> OpenViews(ViewBarView bar)
    {
        Click(bar.FindControl<Button>("ViewButton")!);
        Dispatcher.UIThread.RunJobs();
        return window.GetVisualDescendants().OfType<MenuItem>().Where(x => x.DataContext is IViewChoice && x.IsEffectivelyVisible).ToList();
    }

    private void Press(PhysicalKey key)
    {
        window.KeyPressQwerty(key, RawInputModifiers.None);
        window.KeyReleaseQwerty(key, RawInputModifiers.None);
        Dispatcher.UIThread.RunJobs();
    }

    private void Click(Control button)
    {
        button.BringIntoView();
        Dispatcher.UIThread.RunJobs();
        Point center = button.TranslatePoint(new(button.Bounds.Width / 2, button.Bounds.Height / 2), window)!.Value;
        window.MouseDown(center, MouseButton.Left);
        window.MouseUp(center, MouseButton.Left);
        Dispatcher.UIThread.RunJobs();
    }

    private MenuFlyout RightClick(Control control)
    {
        Dispatcher.UIThread.RunJobs();
        Point center = control.TranslatePoint(new(control.Bounds.Width / 2, Math.Min(control.Bounds.Height / 2, 40)), window)!.Value;
        window.MouseDown(center, MouseButton.Right);
        window.MouseUp(center, MouseButton.Right);
        Dispatcher.UIThread.RunJobs();
        Border card = control.GetVisualAncestors().OfType<Border>().First(x => x.Name == "Card");
        return Assert.IsType<MenuFlyout>(card.ContextFlyout);
    }

    private void Choose(MenuItem item)
    {
        item.Command!.Execute(item.CommandParameter);
        Dispatcher.UIThread.RunJobs();
    }

    private Button Ownership(string kind, string name, string list = "StatusList")
        => Sidebar<ItemsControl>(list).GetVisualDescendants().OfType<Button>()
            .Single(x => x.Classes.Contains(kind) && x.DataContext is ITagChoice choice && choice.Name == name);

    private void Show(GameOwnership ownership)
    {
        library.Show(ownership);
        Dispatcher.UIThread.RunJobs();
    }

    private void Recommend()
        => ChooseFromAccount("RecommendItem");

    // The menu is opened first, as its items are bound only once it has been.
    private void ChooseFromAccount(string item)
    {
        Button account = Find<Button>("AccountButton");
        Click(account);
        MenuFlyout menu = Assert.IsType<MenuFlyout>(account.Flyout);
        Choose(menu.Items.OfType<MenuItem>().Single(x => x.Name == item));
        menu.Hide();
        Dispatcher.UIThread.RunJobs();
    }

    private void Open()
    {
        window.Show();
        ((IMainViewModel)window.DataContext!).SignInCommand.Execute(null);
        Dispatcher.UIThread.RunJobs();
    }

    private CardPageView Games()
        => Find<CardPageView>("ListPage");

    private CardGrid Grid()
        => Games().GetVisualDescendants().OfType<CardGrid>().Single();

    private void ScrollTo(double offset)
    {
        Scroller().Offset = new(0, offset);
        Dispatcher.UIThread.RunJobs();
    }

    private ScrollViewer Scroller()
        => Games().FindControl<ScrollViewer>("CardScroller")!;

    // The text of each badge shown on the one card of the list.
    private IEnumerable<string?> Badges()
    {
        Dispatcher.UIThread.RunJobs();
        return Games().GetVisualDescendants().OfType<WrapPanel>().Single(x => x.Name == "TraitBadges")
            .Children.OfType<Border>().Where(x => x.IsVisible).Select(x => ((TextBlock)x.Child!).Text);
    }

    private IEnumerable<Button> Cards()
        => CardButtons().Where(x => x.Name != "PosterButton");

    // Each card has a button for its details and one for its poster, of which only one is shown.
    private IEnumerable<Button> CardButtons()
        => Games().GetVisualDescendants().OfType<Button>().Where(x => x.Classes.Contains("card"));

    private IEnumerable<string?> Texts(Control control)
        => control.GetVisualDescendants().OfType<TextBlock>().Select(x => x.Text);

    private void Expand(Control filters, string section)
    {
        Dispatcher.UIThread.RunJobs();
        Expander expander = filters.FindControl<Expander>(section)!;
        ToggleButton header = expander.GetVisualDescendants().OfType<ToggleButton>().First();
        header.BringIntoView();
        Click(header);
        Assert.True(expander.IsExpanded);
    }

    private void Drag(Control control, double distance)
    {
        Point start = control.TranslatePoint(new(control.Bounds.Width / 2, control.Bounds.Height / 2), window)!.Value;
        window.MouseDown(start, MouseButton.Left);

        // In several moves, as a pointer does, with the control following it in between.
        for (int step = 1; step <= 10; step++)
        {
            window.MouseMove(start + new Point(distance * step / 10, 0), RawInputModifiers.LeftMouseButton);
            Dispatcher.UIThread.RunJobs();
        }

        window.MouseUp(start + new Point(distance, 0), MouseButton.Left);
        Dispatcher.UIThread.RunJobs();
    }

    private IEnumerable<double> ViewButtonWidths()
        => Find<ViewBarView>("ViewBar").GetVisualDescendants().OfType<Button>()
            .Where(x => x.Classes.Contains("icon")).Select(x => x.Bounds.Width).Distinct();

    // The filter controls are a view of their own, with its own names.
    private T Sidebar<T>(string name)
        where T : Control
        => Find<T>(name) ?? Find<FilterPanelView>("Filters").FindControl<T>(name)!;

    private T Find<T>(string name)
        where T : Control
        => window.FindControl<T>(name) ?? window.FindControl<TitleBar>("Caption")!.FindControl<T>(name)
            ?? window.FindControl<LibraryView>("Lists")!.FindControl<T>(name)!;
}
