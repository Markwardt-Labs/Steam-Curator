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
    public void TabsAndTheAccountMenuSwitchLists()
    {
        Open();

        Click(Find<Button>("WishlistTab"));
        Assert.Equal(GameList.Wishlist, library.List);
        Assert.Contains("active", Find<Button>("WishlistTab").Classes);
        Assert.Contains(Texts(Games()), x => x == "Beta");

        Click(Find<Button>("OwnedTab"));
        Assert.Contains(Texts(Games()), x => x == "Alpha");

        Button account = Find<Button>("AccountButton");
        Click(account);
        MenuFlyout menu = Assert.IsType<MenuFlyout>(account.Flyout);
        Choose(menu.Items.OfType<MenuItem>().Single(x => x.Header is "Ignored"));
        menu.Hide();

        Assert.Equal(GameList.Ignored, library.List);
        Assert.Equal("Ignored games", Find<TextBlock>("TitleText").Text);
        Assert.DoesNotContain("active", Find<Button>("OwnedTab").Classes);
        Assert.Null(window.FindControl<LibraryView>("Lists")!.FindControl<Button>("IgnoredButton"));

        Click(Find<Button>("OwnedTab"));
        Assert.Equal(GameList.Owned, library.List);
        window.Close();
    }

    [AvaloniaFact]
    public void TheTabsShareTheTopOfTheWindowEquallyBesideTheAccountName()
    {
        Open();

        foreach (double width in new[] { 1000d, 1600d })
        {
            window.Width = width;
            Dispatcher.UIThread.RunJobs();
            UniformGrid tabs = Find<UniformGrid>("Tabs");
            Button account = Find<Button>("AccountButton");
            List<Button> buttons = tabs.Children.OfType<Button>().ToList();

            Assert.Equal(4, buttons.Count);
            Assert.All(buttons, x => Assert.Equal(buttons[0].Bounds.Width, x.Bounds.Width, 1.0));
            Assert.Equal(tabs.Bounds.Width, buttons.Sum(x => x.Bounds.Width), 4.0);
            Assert.Equal(tabs.Bounds.Right, account.Bounds.Left, 1.0);

            // Only the window's border is left of the first tab and right of the account name.
            Assert.InRange(buttons[0].TranslatePoint(default, window)!.Value.X, 0, 1);
            Assert.InRange(account.TranslatePoint(new(account.Bounds.Width, 0), window)!.Value.X, width - 1, width);
            Assert.Equal([account], ((Grid)tabs.Parent!).Children.OfType<Button>());
        }

        Assert.Equal("user", Find<TextBlock>("AccountText").Text);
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
        Assert.Equal(["Refresh", "Defaults", "Ignored", "Sign out"], items.Select(x => x.Header));
        Assert.All(items, x => Assert.True(x.IsEffectivelyEnabled));

        test.Resumes(test.SignIn(new OwnedGame { AppId = 2, Name = "Beta" }));
        Choose(items[0]);
        Assert.Equal(["Beta"], library.Games.Select(x => x.Name));

        Choose(items[3]);
        menu.Hide();
        Dispatcher.UIThread.RunJobs();
        Assert.False(((IMainViewModel)window.DataContext!).IsSignedIn);
        Assert.False(account.IsEffectivelyVisible);
        window.Close();
    }

    [AvaloniaFact]
    public void TheOnlyButtonOfACardIsTheOneThatOpensTheGame()
    {
        Open();

        foreach (string tab in new[] { "OwnedTab", "WishlistTab" })
        {
            Click(Find<Button>(tab));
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
        Click(Find<Button>("ShowFiltersButton"));
        Expand(Find<FilterPanelView>("Filters"), "TagSection");

        Button include = Sidebar<ListBox>("TagList").GetVisualDescendants().OfType<Button>()
            .First(x => x.Classes.Contains("include") && x.DataContext is ITagChoice { Name: "Action" });
        Click(include);

        Assert.Equal(["Alpha"], library.Games.Select(x => x.Name));
        Assert.True(Find<Button>("ClearFiltersButton").IsEffectivelyVisible);
        window.Close();
    }

    [AvaloniaFact]
    public void CardsCarryABadgeForEachTraitOfTheirGame()
    {
        test.Trait(2, GameTraits.SinglePlayer | GameTraits.CoOp);
        Open();

        Click(Find<Button>("WishlistTab"));
        Assert.Equal(["SINGLE-PLAYER", "CO-OP"], Badges());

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
        Click(Find<Button>("ShowFiltersButton"));
        Expand(Find<FilterPanelView>("Filters"), "TypeSection");
        ItemsControl traits = Sidebar<ItemsControl>("TraitList");
        Assert.True(traits.IsEffectivelyVisible);
        Assert.Equal(["Single-player", "Multiplayer", "Co-op", "Adult"], Texts(traits).Where(x => x is not ("+" or "−" or null)));

        Click(traits.GetVisualDescendants().OfType<Button>()
            .Single(x => x.Classes.Contains("include") && x.DataContext is ITagChoice { Name: "Single-player" }));

        Assert.Equal(["Alpha"], library.Games.Select(x => x.Name));
        Click(Find<Button>("HideFiltersButton"));
        Assert.Equal(["1"], Texts(Find<Border>("ChosenFiltersBadge")));

        Click(Find<Button>("ShowFiltersButton"));
        Click(Find<Button>("ClearFiltersButton"));
        Assert.Equal(81, library.Games.Count);
        Assert.False(Find<Button>("ClearFiltersButton").IsEffectivelyVisible);
        window.Close();
    }

    [AvaloniaFact]
    public void TheFiltersAreInSectionsThatStartClosedAndSayWhatIsChosen()
    {
        Open();
        Click(Find<Button>("ShowFiltersButton"));
        FilterPanelView filters = Find<FilterPanelView>("Filters");
        List<Expander> sections = filters.GetVisualDescendants().OfType<Expander>().ToList();

        Assert.Equal(["TypeSection", "AppraisalSection", "RatingSection", "ReleaseSection", "PriceSection", "TagSection"], sections.Select(x => x.Name));
        Assert.All(sections, x => Assert.False(x.IsExpanded));
        Assert.Equal(0, filters.FindControl<ListBox>("TagList")!.Bounds.Height);

        library.Release.Choose(new() { Period = ReleasePeriod.Upcoming });
        Dispatcher.UIThread.RunJobs();

        TextBlock summary = sections[3].GetVisualDescendants().OfType<TextBlock>().Single(x => x.Text == "Upcoming");
        Assert.True(summary.IsEffectivelyVisible);
        Assert.True(summary.Bounds.Width > 0);
        window.Close();
    }

    [AvaloniaFact]
    public void RatingShortcutsAndTypedBoundsFilterTheList()
    {
        Open();
        Click(Find<Button>("WishlistTab"));
        Click(Find<Button>("ShowFiltersButton"));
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
    public void TheAppraisalListsAndDatePickersChooseTheirBounds()
    {
        Open();
        Click(Find<Button>("ShowFiltersButton"));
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

        library.ClearFiltersCommand.Execute(null);
        Dispatcher.UIThread.RunJobs();

        Assert.Null(from.SelectedDate);
        Assert.Null(to.SelectedDate);
        Assert.Equal(0, minimum.SelectedIndex);
        Assert.False(library.HasChosenFilters);
        window.Close();
    }

    [AvaloniaFact]
    public void DefaultsChosenFromTheAccountMenuFilterTheListAndAreWhatResetReturnsTo()
    {
        Open();
        Button account = Find<Button>("AccountButton");
        Click(account);
        MenuFlyout menu = Assert.IsType<MenuFlyout>(account.Flyout);

        Choose(menu.Items.OfType<MenuItem>().Single(x => x.Header is "Defaults"));
        menu.Hide();
        Dispatcher.UIThread.RunJobs();

        DefaultsView page = window.FindControl<LibraryView>("Lists")!.FindControl<DefaultsView>("DefaultsPage")!;
        Assert.True(page.IsEffectivelyVisible);
        Assert.False(Games().IsEffectivelyVisible);
        FilterPanelView filters = page.FindControl<FilterPanelView>("DefaultFilters")!;
        Expand(filters, "TagSection");
        ListBox tags = filters.FindControl<ListBox>("TagList")!;
        Assert.True(tags.Bounds.Height > 50);
        Click(tags.GetVisualDescendants().OfType<Button>()
            .First(x => x.Classes.Contains("include") && x.DataContext is ITagChoice { Name: "Action" }));
        Assert.Equal(81, library.Games.Count);

        Click(page.FindControl<Button>("SaveDefaultsButton")!);

        Assert.False(page.IsEffectivelyVisible);
        Assert.True(Games().IsEffectivelyVisible);
        Assert.Equal(["Alpha"], library.Games.Select(x => x.Name));
        test.DefaultsStore.Verify(x => x.Save("user", It.Is<FilterDefaults>(d => d.IncludedTags.Single().Name == "Action"), It.IsAny<CancellationToken>()));

        Click(Find<Button>("ShowFiltersButton"));
        Button reset = Sidebar<Button>("ResetFiltersButton");
        Assert.True(reset.IsEffectivelyVisible);
        Assert.False(reset.IsEffectivelyEnabled);

        Point place = reset.TranslatePoint(default, window)!.Value;
        Click(Sidebar<Button>("ClearFiltersButton"));
        Assert.Equal(81, library.Games.Count);
        Assert.True(reset.IsEffectivelyEnabled);

        // Not moved under the pointer by Clear going away.
        Assert.Equal(place, reset.TranslatePoint(default, window)!.Value);

        Click(reset);

        Assert.Equal(["Alpha"], library.Games.Select(x => x.Name));
        Assert.False(reset.IsEffectivelyEnabled);
        window.Close();
    }

    [AvaloniaFact]
    public void SavedDefaultsFilterTheListFromTheStartAndShowInTheCollapsedSidebar()
    {
        test.Defaults = new() { IncludedTags = [new() { Id = 1, Name = "Action" }] };

        Open();

        Assert.Equal(["Alpha"], library.Games.Select(x => x.Name));
        Assert.Equal(["1"], Texts(Find<Border>("ChosenFiltersBadge")));
        window.Close();
    }

    [AvaloniaFact]
    public void TheFilterSidebarStartsCollapsedAndOpensAndCloses()
    {
        Open();
        Border sidebar = Find<Border>("FilterSidebar");
        double collapsed = sidebar.Bounds.Width;
        double list = Games().Bounds.Width;
        Assert.False(Find<FilterPanelView>("Filters").IsEffectivelyVisible);
        Assert.True(Find<Button>("ShowFiltersButton").IsEffectivelyVisible);
        Assert.False(Find<Border>("ChosenFiltersBadge").IsEffectivelyVisible);
        Assert.InRange(collapsed, 1, 40);

        Click(Find<Button>("ShowFiltersButton"));

        Assert.True(Find<FilterPanelView>("Filters").IsEffectivelyVisible);
        Assert.False(Find<Button>("ShowFiltersButton").IsEffectivelyVisible);
        Assert.Equal(220, sidebar.Bounds.Width);
        Assert.True(Games().Bounds.Width < list);

        library.Tags.Choices.Single(x => x.Name == "Action").IncludeCommand.Execute(null);
        library.Tags.Choices.Single(x => x.Name == "Horror").ExcludeCommand.Execute(null);
        Click(Find<Button>("HideFiltersButton"));

        Assert.False(Find<FilterPanelView>("Filters").IsEffectivelyVisible);
        Assert.Equal(collapsed, sidebar.Bounds.Width);
        Border badge = Find<Border>("ChosenFiltersBadge");
        Assert.True(badge.IsEffectivelyVisible);
        Assert.Equal(["2"], Texts(badge));
        Assert.Equal(["Alpha"], library.Games.Select(x => x.Name));
        window.Close();
    }

    [AvaloniaFact]
    public void ListsAreGridsShownAPageAtATime()
    {
        Open();
        List<Control> cards = Games().GetVisualDescendants().OfType<CardGrid>().Single().Children.ToList();

        Assert.Equal(24, cards.Count);
        Assert.Equal(81, library.Games.Count);
        Assert.Equal(cards[0].Bounds.Y, cards[1].Bounds.Y);
        Assert.True(cards[1].Bounds.X >= cards[0].Bounds.Right);
        TextBlock page = Pager().FindControl<TextBlock>("PageText")!;
        Assert.True(page.IsEffectivelyVisible);
        Assert.Equal("Page 1 of 4", page.Text);
        Assert.False(Pager().FindControl<Button>("PreviousPageButton")!.IsEffectivelyEnabled);

        Scroller().Offset = new(0, 600);
        Click(Pager().FindControl<Button>("NextPageButton")!);

        Assert.Equal("Page 2 of 4", page.Text);
        Assert.Equal(0, Scroller().Offset.Y);
        Assert.Contains(Texts(Games()), x => x == "Filler 24");
        Assert.DoesNotContain(Texts(Games()), x => x == "Alpha");

        Click(Pager().FindControl<Button>("FirstPageButton")!);
        Assert.Contains(Texts(Games()), x => x == "Alpha");

        Click(Find<Button>("WishlistTab"));
        Assert.False(page.IsEffectivelyVisible);
        window.Close();
    }

    [AvaloniaFact]
    public void ClickingAGameShowsItsDetailsAndGoingBackKeepsThePlace()
    {
        test.Store.Setup(x => x.GetDetails(It.IsAny<uint>(), It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new StoreGameDetails { Game = new() { AppId = 1, Name = "Alpha" }, ShortDescription = "A fine game" });
        Open();
        Click(Pager().FindControl<Button>("NextPageButton")!);
        Scroller().Offset = new(0, 600);
        Dispatcher.UIThread.RunJobs();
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
        Assert.Equal(1, library.Pager.Page);
        Assert.True(offset > 0);
        Assert.Equal(offset, Scroller().Offset.Y);
        window.Close();
    }

    [AvaloniaFact]
    public void ASharedGameIsMarkedAndCanStillBeWishlisted()
    {
        Open();
        test.Resumes(test.SignIn(new OwnedGame { AppId = 1, Name = "Alpha", IsShared = true }));

        window.KeyPressQwerty(PhysicalKey.F5, RawInputModifiers.None);
        Dispatcher.UIThread.RunJobs();

        TextBlock mark = Games().GetVisualDescendants().OfType<TextBlock>().Single(x => x.Text == "SHARED WITH YOU");
        Assert.True(mark.IsEffectivelyVisible);
        Assert.True(mark.Bounds.Width > 0);
        MenuFlyout menu = RightClick(Cards().Single());
        Assert.True(menu.Items.OfType<MenuItem>().Single(x => Equals(x.Header, "Add to wishlist")).IsVisible);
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
    public void ARefreshLeavesTheListUsableAndWhereItWasScrolled()
    {
        Open();
        Click(Pager().FindControl<Button>("NextPageButton")!);
        Scroller().Offset = new(0, 600);
        Dispatcher.UIThread.RunJobs();
        double offset = Scroller().Offset.Y;
        ObservableCollection<IGameCard> cards = library.Page.Cards;
        OwnedGame[] before = [.. library.Games.Select(x => x.Owned!)];
        TaskCompletionSource<SteamSignIn> steam = test.ResumesSlowly(test.SignIn(before));

        window.KeyPressQwerty(PhysicalKey.F5, RawInputModifiers.None);
        Dispatcher.UIThread.RunJobs();

        Assert.True(Find<TextBlock>("StatusText").IsEffectivelyVisible);
        Assert.All(library.Page.Cards, x => Assert.True(x.Entry.ToggleIgnoreCommand.CanExecute(null)));

        // The last game of the shown page is gone, so the first of the next one moves up into it.
        steam.SetResult(test.SignIn([.. before.Where(x => x.Name != "Filler 47")]));
        Dispatcher.UIThread.RunJobs();

        Assert.Same(cards, library.Page.Cards);
        Assert.Equal("Filler 48", cards[^1].Entry.Name);
        Assert.Equal(24, Games().GetVisualDescendants().OfType<CardGrid>().Single().Children.Count);
        Assert.Equal(1, library.Pager.Page);
        Assert.True(offset > 0);
        Assert.InRange(Scroller().Offset.Y, offset - 5, offset + 5);
        window.Close();
    }

    [AvaloniaFact]
    public void RightClickingACardOffersAppraisalWishlistAndIgnore()
    {
        Open();
        Click(Find<Button>("WishlistTab"));

        MenuFlyout menu = RightClick(Cards().Single());

        Assert.True(menu.IsOpen);
        Assert.Null(library.Details);
        List<MenuItem> items = menu.Items.OfType<MenuItem>().ToList();
        Assert.Equal(
            ["Favorite", "Love", "Like", "Dislike", "Hate", "No appraisal", "Remove from wishlist", "Ignore"],
            items.Select(x => x.Header));
        Assert.All(items, x => Assert.True(x.IsVisible && x.IsEffectivelyEnabled));

        Choose(items[1]);
        Choose(items[6]);
        Choose(items[7]);

        test.AppraisalStore.Verify(x => x.Set("user", 2, Appraisal.Love, It.IsAny<CancellationToken>()));
        test.Account.Verify(x => x.SetWishlisted(test.Web, 2, false, It.IsAny<CancellationToken>()));
        test.Account.Verify(x => x.SetIgnored(test.Web, 2, true, It.IsAny<CancellationToken>()));
        Assert.Equal("Add to wishlist", items[6].Header);
        Assert.Equal("Unignore", items[7].Header);

        // Only the appraisal the game has is ticked.
        Assert.Equal(["Love"], items.Where(x => x.Icon is TextBlock { IsVisible: true }).Select(x => x.Header));
        Choose(items[5]);
        Assert.DoesNotContain(items, x => x.Icon is TextBlock { IsVisible: true });
        menu.Hide();
        window.Close();
    }

    [AvaloniaFact]
    public void TheMenuOffersNoWishlistForAnOwnedGame()
    {
        Open();

        MenuFlyout menu = RightClick(Cards().First());

        Assert.True(menu.IsOpen);
        Assert.False(menu.Items.OfType<MenuItem>().Single(x => Equals(x.Header, "Add to wishlist")).IsVisible);
        test.Account.Verify(x => x.SetIgnored(It.IsAny<WebSignIn>(), It.IsAny<uint>(), It.IsAny<bool>(), It.IsAny<CancellationToken>()), Times.Never);
        menu.Hide();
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

    private void Open()
    {
        window.Show();
        ((IMainViewModel)window.DataContext!).SignInCommand.Execute(null);
        Dispatcher.UIThread.RunJobs();
    }

    private CardPageView Games()
        => Find<CardPageView>("ListPage");

    private PagerView Pager()
        => Find<PagerView>("ListPager");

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
        => Games().GetVisualDescendants().OfType<Button>().Where(x => x.Classes.Contains("card"));

    private IEnumerable<string?> Texts(Control control)
        => control.GetVisualDescendants().OfType<TextBlock>().Select(x => x.Text);

    private void Click(Button button)
    {
        Dispatcher.UIThread.RunJobs();
        Point center = button.TranslatePoint(new(button.Bounds.Width / 2, button.Bounds.Height / 2), window)!.Value;
        window.MouseDown(center, MouseButton.Left);
        window.MouseUp(center, MouseButton.Left);
        Dispatcher.UIThread.RunJobs();
    }

    private void Expand(FilterPanelView filters, string section)
    {
        Dispatcher.UIThread.RunJobs();
        Expander expander = filters.FindControl<Expander>(section)!;
        ToggleButton header = expander.GetVisualDescendants().OfType<ToggleButton>().First();
        header.BringIntoView();
        Click(header);
        Assert.True(expander.IsExpanded);
    }

    // The filter controls are a view of their own, with its own names.
    private T Sidebar<T>(string name)
        where T : Control
        => Find<T>(name) ?? Find<FilterPanelView>("Filters").FindControl<T>(name)!;

    private T Find<T>(string name)
        where T : Control
        => window.FindControl<T>(name) ?? window.FindControl<LibraryView>("Lists")!.FindControl<T>(name)!;
}
