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
    public void TabsAndTheIgnoredButtonSwitchLists()
    {
        Open();

        Click(Find<Button>("WishlistTab"));
        Assert.Equal(GameList.Wishlist, library.List);
        Assert.Contains("active", Find<Button>("WishlistTab").Classes);
        Assert.Contains(Texts(Games()), x => x == "Beta");

        Click(Find<Button>("OwnedTab"));
        Assert.Contains(Texts(Games()), x => x == "Alpha");

        Click(Find<Button>("IgnoredButton"));
        Assert.Equal(GameList.Ignored, library.List);
        window.Close();
    }

    [AvaloniaFact]
    public void RowButtonsChangeTheWishlist()
    {
        Open();
        Click(Find<Button>("WishlistTab"));

        Button wishlist = Games().GetVisualDescendants().OfType<Button>().Single(x => x.Classes.Contains("wishlist"));
        Assert.True(wishlist.IsEffectivelyEnabled);
        Click(wishlist);

        test.Account.Verify(x => x.SetWishlisted(test.Web, 2, false, It.IsAny<CancellationToken>()));
        Assert.Equal("♡ Wishlist", wishlist.Content);
        window.Close();
    }

    [AvaloniaFact]
    public void TagButtonsFilterTheList()
    {
        Open();
        Click(Find<Button>("ShowTagsButton"));

        Button include = Find<ListBox>("TagList").GetVisualDescendants().OfType<Button>()
            .First(x => x.Classes.Contains("include") && x.DataContext is ITagChoice { Name: "Action" });
        Click(include);

        Assert.Equal(["Alpha"], library.Games.Select(x => x.Name));
        Assert.True(Find<Button>("ClearTagsButton").IsEffectivelyVisible);
        window.Close();
    }

    [AvaloniaFact]
    public void TheTagSidebarStartsCollapsedAndOpensAndCloses()
    {
        Open();
        Border sidebar = Find<Border>("TagSidebar");
        double collapsed = sidebar.Bounds.Width;
        double list = Games().Bounds.Width;
        Assert.False(Find<ListBox>("TagList").IsEffectivelyVisible);
        Assert.True(Find<Button>("ShowTagsButton").IsEffectivelyVisible);
        Assert.False(Find<Border>("ChosenTagsBadge").IsEffectivelyVisible);
        Assert.InRange(collapsed, 1, 40);

        Click(Find<Button>("ShowTagsButton"));

        Assert.True(Find<ListBox>("TagList").IsEffectivelyVisible);
        Assert.False(Find<Button>("ShowTagsButton").IsEffectivelyVisible);
        Assert.Equal(220, sidebar.Bounds.Width);
        Assert.True(Games().Bounds.Width < list);

        library.Tags.Choices.Single(x => x.Name == "Action").IncludeCommand.Execute(null);
        library.Tags.Choices.Single(x => x.Name == "Horror").ExcludeCommand.Execute(null);
        Click(Find<Button>("HideTagsButton"));

        Assert.False(Find<ListBox>("TagList").IsEffectivelyVisible);
        Assert.Equal(collapsed, sidebar.Bounds.Width);
        Border badge = Find<Border>("ChosenTagsBadge");
        Assert.True(badge.IsEffectivelyVisible);
        Assert.Equal(["2"], Texts(badge));
        Assert.Equal(["Alpha"], library.Games.Select(x => x.Name));
        window.Close();
    }

    [AvaloniaFact]
    public void ClickingAGameShowsItsDetailsAndGoingBackKeepsTheScrollPosition()
    {
        test.Store.Setup(x => x.GetDetails(It.IsAny<uint>(), It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new StoreGameDetails { Game = new() { AppId = 1, Name = "Alpha" }, ShortDescription = "A fine game" });
        Open();
        ScrollViewer scroller = Games().GetVisualDescendants().OfType<ScrollViewer>().First();
        scroller.Offset = new(0, 600);
        Dispatcher.UIThread.RunJobs();
        Vector offset = scroller.Offset;
        Button row = Games().GetVisualDescendants().OfType<Button>().First(x => x.Classes.Contains("row") && x.IsEffectivelyVisible);

        Click(row);

        Assert.NotNull(library.Details);
        DetailsView details = window.FindControl<LibraryView>("Lists")!.FindControl<DetailsView>("DetailsPage")!;
        Assert.True(details.IsEffectivelyVisible);
        Assert.Contains(Texts(details), x => x == "A fine game");
        Assert.False(Games().IsEffectivelyVisible);

        Click(Find<Button>("BackButton"));

        Assert.True(Games().IsEffectivelyVisible);
        Assert.True(offset.Y > 0);
        // Virtualized rows can shift the offset by a rounding amount.
        Assert.InRange(scroller.Offset.Y, offset.Y - 5, offset.Y + 5);
        window.Close();
    }

    [AvaloniaFact]
    public void ASharedGameIsMarkedAndKeepsItsWishlistButton()
    {
        Open();
        test.Resumes(test.SignIn(new OwnedGame { AppId = 1, Name = "Alpha", IsShared = true }));

        window.KeyPressQwerty(PhysicalKey.F5, RawInputModifiers.None);
        Dispatcher.UIThread.RunJobs();

        TextBlock mark = Games().GetVisualDescendants().OfType<TextBlock>().Single(x => x.Text == "SHARED");
        Assert.True(mark.IsEffectivelyVisible);
        Assert.True(mark.Bounds.Width > 0);
        Assert.True(Games().GetVisualDescendants().OfType<Button>().Single(x => x.Classes.Contains("wishlist")).IsEffectivelyVisible);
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
        ScrollViewer scroller = Games().GetVisualDescendants().OfType<ScrollViewer>().First();
        scroller.Offset = new(0, 600);
        Dispatcher.UIThread.RunJobs();
        double offset = scroller.Offset.Y;
        OwnedGame[] before = [.. library.Games.Select(x => x.Owned!)];
        TaskCompletionSource<SteamSignIn> steam = test.ResumesSlowly(test.SignIn(before));

        window.KeyPressQwerty(PhysicalKey.F5, RawInputModifiers.None);
        Dispatcher.UIThread.RunJobs();

        Assert.True(Find<TextBlock>("StatusText").IsEffectivelyVisible);
        Assert.All(
            Games().GetVisualDescendants().OfType<Button>().Where(x => x.Classes.Contains("ignore")),
            x => Assert.True(x.IsEffectivelyEnabled));

        // One game gone from the end and one new at the end, as the filler games sort by name below Alpha.
        steam.SetResult(test.SignIn([.. before.Where(x => x.Name != "Filler 80"), new() { AppId = 999, Name = "Zulu" }]));
        Dispatcher.UIThread.RunJobs();

        Assert.Equal("Zulu", library.Games[^1].Name);
        Assert.DoesNotContain(library.Games, x => x.Name == "Filler 80");
        Assert.True(offset > 0);
        // Virtualized rows can shift the offset by a rounding amount.
        Assert.InRange(scroller.Offset.Y, offset - 5, offset + 5);
        window.Close();
    }

    private void Open()
    {
        window.Show();
        ((IMainViewModel)window.DataContext!).SignInCommand.Execute(null);
        Dispatcher.UIThread.RunJobs();
    }

    private ListBox Games()
        => Find<ListBox>("Games");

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

    private T Find<T>(string name)
        where T : Control
        => window.FindControl<T>(name) ?? window.FindControl<LibraryView>("Lists")!.FindControl<T>(name)!;
}
