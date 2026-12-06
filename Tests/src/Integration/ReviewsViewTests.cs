namespace Markwardt.SteamCurator.Tests;

public sealed class ReviewsViewTests
{
    private readonly TestLibrary test = new();
    private readonly List<StoreReviewQuery> asked = [];
    private readonly LibraryViewModel library;
    private readonly MainWindow window;
    private TaskCompletionSource<StoreReviewPage>? held;

    public ReviewsViewTests()
    {
        test.Add(1, "Alpha");
        test.Store.Setup(x => x.GetDetails(1, "CA", It.IsAny<CancellationToken>()))
            .ReturnsAsync(new StoreGameDetails { Game = new() { AppId = 1, Name = "Alpha" }, DescriptionMarkup = "About." });
        test.Store.Setup(x => x.GetReviews(It.IsAny<StoreReviewQuery>(), It.IsAny<CancellationToken>()))
            .Returns((StoreReviewQuery query, CancellationToken _) =>
            {
                asked.Add(query);
                return held?.Task ?? Task.FromResult(Page(query.Cursor is null ? 1 : 2));
            });
        test.Library
            .Setup(x => x.SignIn("user", "secret", It.IsAny<IAuthenticator>(), It.IsAny<IProgress<string>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(test.Session);
        test.Resumes(test.SignIn(new OwnedGame { AppId = 1, Name = "Alpha" }));
        test.Defaults = new() { IncludedOwnership = GameOwnership.Owned };
        library = test.Create();
        MainViewModel viewModel = new(test.Library.Object, Mock.Of<ISteamGuardPrompt>(), Mock.Of<ISessionStore>(), library)
        {
            Username = "user",
            Password = "secret"
        };
        window = new() { DataContext = viewModel };
    }

    [AvaloniaTheory]
    [InlineData(1000, 560)]
    [InlineData(1920, 1080)]
    public void TheReviewsStandBesideTheDescriptionUnderTheFactsAndKeepTheirChoicesWithinTheColumn(int width, int height)
    {
        window.Width = width;
        window.Height = height;
        Open();
        ReviewsView view = Reviews();
        StackPanel side = Details().FindControl<StackPanel>("SideColumn")!;
        Border facts = side.Children.OfType<Border>().Last();

        Assert.True(Top(view, Details()) >= Top(facts, Details()) + facts.Bounds.Height);
        Assert.Equal(side.Bounds.Width, view.Bounds.Width, 1.0);
        Assert.Same(side, view.GetVisualAncestors().OfType<StackPanel>().First(x => x.Name == "SideColumn"));
        UniformGrid filters = view.FindControl<UniformGrid>("ReviewFilters")!;
        Assert.All(filters.Children.Where(x => x.IsVisible), x => Assert.True(x.Bounds.Right <= filters.Bounds.Width + 1));
        Assert.Equal(10, view.FindControl<ItemsControl>("ReviewList")!.ItemCount);
        Assert.Contains(view.GetVisualDescendants().OfType<DescriptionView>().First().GetVisualDescendants().OfType<SelectableTextBlock>(),
            x => x.Inlines!.OfType<Run>().Any(run => run.Text!.StartsWith("Review 0 of page 1", StringComparison.Ordinal)));
        window.Close();
    }

    [AvaloniaFact]
    public void ChoosingInABoxReadsAgainAndResettingPutsTheBoxesBack()
    {
        Open();
        ReviewsView view = Reviews();
        ComboBox kind = view.FindControl<ComboBox>("ReviewKindBox")!;
        Assert.Equal("All reviews", kind.SelectedItem);
        Assert.False(view.FindControl<Button>("ReviewResetButton")!.IsVisible);

        kind.SelectedIndex = 2;
        view.FindControl<CheckBox>("ReviewDeckBox")!.IsChecked = true;
        Dispatcher.UIThread.RunJobs();

        Assert.Equal(ReviewKind.Negative, asked[^1].Kind);
        Assert.True(asked[^1].IsSteamDeckOnly);
        Assert.True(view.FindControl<Button>("ReviewResetButton")!.IsVisible);

        library.Details!.Reviews.ResetCommand.Execute(null);
        Dispatcher.UIThread.RunJobs();

        Assert.Equal(0, kind.SelectedIndex);
        Assert.False(view.FindControl<CheckBox>("ReviewDeckBox")!.IsChecked);
        Assert.Equal(ReviewKind.All, asked[^1].Kind);
        window.Close();
    }

    [AvaloniaFact]
    public void TurningThePageShowsItFromTheTopOfTheReviews()
    {
        Open();
        ReviewsView view = Reviews();
        ScrollViewer scroller = Details().FindControl<ScrollViewer>("Scroller")!;
        scroller.ScrollToEnd();
        Dispatcher.UIThread.RunJobs();
        TextBlock heading = view.FindControl<TextBlock>("ReviewsHeading")!;
        Assert.True(Top(heading, scroller) < 0);

        PagerView pager = view.FindControl<PagerView>("ReviewPager")!;
        ClickOn(pager.FindControl<Button>("NextPageButton")!);

        Assert.Equal("Page 2 of 3", pager.FindControl<TextBlock>("PageText")!.Text);
        Assert.InRange(Top(heading, scroller), -1, scroller.Bounds.Height);
        window.Close();
    }

    [AvaloniaFact]
    public void ChangingAFilterLeavesTheScreenWhereItIsWhileReading()
    {
        window.Height = 600;
        Open();
        ReviewsView view = Reviews();
        ScrollViewer scroller = Details().FindControl<ScrollViewer>("Scroller")!;
        view.FindControl<TextBlock>("ReviewsHeading")!.BringIntoView();
        scroller.Offset = new(0, scroller.Offset.Y + Top(view, scroller));
        Dispatcher.UIThread.RunJobs();
        double offset = scroller.Offset.Y;
        held = new();

        view.FindControl<ComboBox>("ReviewKindBox")!.SelectedIndex = 1;
        Dispatcher.UIThread.RunJobs();

        Assert.Empty(library.Details!.Reviews.Items);
        Assert.Equal(offset, scroller.Offset.Y);

        held.SetResult(Page(1));
        Dispatcher.UIThread.RunJobs();

        Assert.Equal(10, library.Details.Reviews.Items.Count);
        Assert.Equal(offset, scroller.Offset.Y);
        Assert.Equal(0, view.MinHeight);
        window.Close();
    }

    [AvaloniaFact]
    public void ALongReviewIsCutShortUntilItsButtonIsPressed()
    {
        Open();
        ReviewsView view = Reviews();
        Border body = view.GetVisualDescendants().OfType<Border>().First(x => x.Name == "ReviewBody");
        double cut = body.Bounds.Height;
        Button expand = view.GetVisualDescendants().OfType<Button>().First(x => x.Classes.Contains("expand") && x.IsVisible);

        expand.Command!.Execute(null);
        Dispatcher.UIThread.RunJobs();

        Assert.True(cut <= 168);
        Assert.True(body.Bounds.Height > cut);
        window.Close();
    }

    private void Open()
    {
        window.Show();
        ((IMainViewModel)window.DataContext!).SignInCommand.Execute(null);
        Dispatcher.UIThread.RunJobs();
        library.Games[0].OpenCommand.Execute(null);
        Dispatcher.UIThread.RunJobs();
    }

    private DetailsView Details()
        => window.FindControl<LibraryView>("Lists")!.FindControl<DetailsView>("DetailsPage")!;

    private ReviewsView Reviews()
        => Details().FindControl<ReviewsView>("DetailsReviews")!;

    private double Top(Control control, Visual within)
        => control.TranslatePoint(default, within)!.Value.Y;

    private void ClickOn(Control control)
    {
        control.BringIntoView();
        Dispatcher.UIThread.RunJobs();
        Point center = control.TranslatePoint(new(control.Bounds.Width / 2, control.Bounds.Height / 2), window)!.Value;
        window.MouseDown(center, MouseButton.Left);
        window.MouseUp(center, MouseButton.Left);
        Dispatcher.UIThread.RunJobs();
    }

    // The first review of a page is a long one.
    private StoreReviewPage Page(int number)
        => new()
        {
            Reviews = Enumerable.Range(0, 10)
                .Select(x => new StoreReview
                {
                    SteamId = $"{number}{x}",
                    Text = $"Review {x} of page {number}" + (x == 0 ? string.Concat(Enumerable.Repeat("\nAnd more.", 30)) : string.Empty),
                    Language = "english",
                    IsPositive = x % 2 == 0,
                    Created = DateTimeOffset.UnixEpoch,
                    Updated = DateTimeOffset.UnixEpoch,
                    Response = x == 1 ? "Thanks." : null
                })
                .ToList(),
            Cursor = $"{number + 1}",
            Total = 30,
            ScoreLabel = "Very Positive",
            Positive = 27,
            Negative = 3
        };
}
