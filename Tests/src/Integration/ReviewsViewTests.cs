namespace Markwardt.SteamCurator.Tests;

public sealed class ReviewsViewTests
{
    private readonly TestLibrary test = new();
    private readonly List<StoreReviewQuery> asked = [];
    private readonly LibraryViewModel library;
    private readonly MainWindow window;

    public ReviewsViewTests()
    {
        test.Add(1, "Alpha");
        test.Store.Setup(x => x.GetDetails(1, "CA", It.IsAny<CancellationToken>()))
            .ReturnsAsync(new StoreGameDetails { Game = new() { AppId = 1, Name = "Alpha" }, DescriptionMarkup = "About." });
        test.Store.Setup(x => x.GetReviews(It.IsAny<StoreReviewQuery>(), It.IsAny<CancellationToken>()))
            .Returns((StoreReviewQuery query, CancellationToken _) =>
            {
                asked.Add(query);
                return Task.FromResult(Page(query.Kind, query.Cursor is null ? 1 : 2));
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
    public void TheReviewsFillTheWidthUnderTheDescriptionAndFactsWithThePositiveBesideTheNegative(int width, int height)
    {
        window.Width = width;
        window.Height = height;
        Open();
        ReviewsView view = Reviews();
        Grid columns = Details().FindControl<Grid>("Columns")!;
        ReviewColumnView positive = view.FindControl<ReviewColumnView>("PositiveColumn")!;
        ReviewColumnView negative = view.FindControl<ReviewColumnView>("NegativeColumn")!;

        Assert.True(Top(view, Details()) >= Top(columns, Details()) + columns.Bounds.Height);
        Assert.Equal(columns.Bounds.Width, view.Bounds.Width, 1.0);
        Assert.Equal(Top(positive, view), Top(negative, view), 1.0);
        Assert.True(positive.TranslatePoint(new(positive.Bounds.Width, 0), view)!.Value.X <= negative.TranslatePoint(default, view)!.Value.X);
        Assert.Equal(positive.Bounds.Width, negative.Bounds.Width, 1.0);
        Assert.True(negative.TranslatePoint(new(negative.Bounds.Width, 0), view)!.Value.X <= view.Bounds.Width + 1);
        Assert.Equal("POSITIVE REVIEWS", positive.FindControl<TextBlock>("ColumnHeading")!.Text);
        Assert.Equal("NEGATIVE REVIEWS", negative.FindControl<TextBlock>("ColumnHeading")!.Text);
        Assert.Equal(10, positive.FindControl<ItemsControl>("ReviewList")!.ItemCount);
        Assert.Equal(10, negative.FindControl<ItemsControl>("ReviewList")!.ItemCount);
        Assert.Contains(positive.GetVisualDescendants().OfType<DescriptionView>().First().GetVisualDescendants().OfType<SelectableTextBlock>(),
            x => x.Inlines!.OfType<Run>().Any(run => run.Text!.StartsWith("Positive 0 of page 1", StringComparison.Ordinal)));
        Assert.Contains(negative.GetVisualDescendants().OfType<DescriptionView>().First().GetVisualDescendants().OfType<SelectableTextBlock>(),
            x => x.Inlines!.OfType<Run>().Any(run => run.Text!.StartsWith("Negative 0 of page 1", StringComparison.Ordinal)));
        Assert.Empty(view.GetVisualDescendants().OfType<ComboBox>());
        window.Close();
    }

    [AvaloniaFact]
    public void TurningOneColumnsPageShowsItFromTheTopOfTheReviewsAndLeavesTheOtherAlone()
    {
        Open();
        ReviewsView view = Reviews();
        ScrollViewer scroller = Details().FindControl<ScrollViewer>("Scroller")!;
        scroller.ScrollToEnd();
        Dispatcher.UIThread.RunJobs();
        TextBlock heading = view.FindControl<TextBlock>("ReviewsHeading")!;
        Assert.True(Top(heading, scroller) < 0);

        PagerView pager = view.FindControl<ReviewColumnView>("NegativeColumn")!.FindControl<PagerView>("ReviewPager")!;
        ClickOn(pager.FindControl<Button>("NextPageButton")!);

        Assert.Equal("Page 2 of 3", pager.FindControl<TextBlock>("PageText")!.Text);
        Assert.Equal("Page 1 of 3", view.FindControl<ReviewColumnView>("PositiveColumn")!.FindControl<PagerView>("ReviewPager")!.FindControl<TextBlock>("PageText")!.Text);
        Assert.Equal(3, asked.Count);
        Assert.Equal(ReviewKind.Negative, Assert.Single(asked, x => x.Cursor == "2").Kind);
        Assert.InRange(Top(heading, scroller), -1, scroller.Bounds.Height);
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
    private StoreReviewPage Page(ReviewKind kind, int number)
        => new()
        {
            Reviews = Enumerable.Range(0, 10)
                .Select(x => new StoreReview
                {
                    SteamId = $"{kind}{number}{x}",
                    Text = $"{kind} {x} of page {number}" + (x == 0 ? string.Concat(Enumerable.Repeat("\nAnd more.", 30)) : string.Empty),
                    Language = "english",
                    IsPositive = kind == ReviewKind.Positive,
                    Created = DateTimeOffset.UnixEpoch,
                    Updated = DateTimeOffset.UnixEpoch,
                    Response = x == 1 ? "Thanks." : null
                })
                .ToList(),
            Cursor = $"{number + 1}",
            Total = 30
        };
}
