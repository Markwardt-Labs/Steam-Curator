namespace Markwardt.SteamCurator.Tests;

public sealed class DetailsTabsTests
{
    private readonly TestLibrary test = new();
    private readonly List<StoreReviewQuery> asked = [];
    private readonly LibraryViewModel library;
    private readonly MainWindow window;

    public DetailsTabsTests()
    {
        test.Add(1, "Alpha");
        test.Store.Setup(x => x.GetDetails(1, "CA", It.IsAny<CancellationToken>()))
            .ReturnsAsync(new StoreGameDetails { Game = new() { AppId = 1, Name = "Alpha" }, DescriptionMarkup = "About this." });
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

    [AvaloniaFact]
    public void TheOverviewIsShownFirstAndTheTabsSwitchBetweenItAndTheDetails()
    {
        Open();
        DetailsView details = Details();
        Grid overview = details.FindControl<Grid>("Columns")!;
        Grid read = details.FindControl<Grid>("DetailColumns")!;
        Button overviewTab = details.FindControl<Button>("OverviewTab")!;
        Button detailsTab = details.FindControl<Button>("DetailsTab")!;

        Assert.True(overview.IsEffectivelyVisible);
        Assert.False(read.IsVisible);
        Assert.Contains("active", overviewTab.Classes);
        Assert.DoesNotContain("active", detailsTab.Classes);

        detailsTab.Command!.Execute(null);
        Dispatcher.UIThread.RunJobs();

        Assert.True(library.Details!.IsDetailsShown);
        Assert.False(overview.IsVisible);
        Assert.True(read.IsEffectivelyVisible);
        Assert.Contains("active", detailsTab.Classes);
        Assert.DoesNotContain("active", overviewTab.Classes);

        overviewTab.Command!.Execute(null);
        Dispatcher.UIThread.RunJobs();

        Assert.True(overview.IsEffectivelyVisible);
        Assert.False(read.IsVisible);
        window.Close();
    }

    [AvaloniaTheory]
    [InlineData(1000, 560)]
    [InlineData(1920, 1080)]
    public void TheDetailsHaveTheDescriptionThenThePositiveThenTheNegativeReviewsSideBySide(int width, int height)
    {
        window.Width = width;
        window.Height = height;
        Open();
        ShowDetails();
        DetailsView details = Details();
        StackPanel about = details.FindControl<StackPanel>("AboutColumn")!;
        ReviewColumnView positive = details.FindControl<ReviewColumnView>("PositiveColumn")!;
        ReviewColumnView negative = details.FindControl<ReviewColumnView>("NegativeColumn")!;

        Assert.Equal(Top(about, details), Top(positive, details), 1.0);
        Assert.Equal(Top(positive, details), Top(negative, details), 1.0);
        Assert.True(Right(about, details) <= Left(positive, details));
        Assert.True(Right(positive, details) <= Left(negative, details));
        Assert.True(Right(negative, details) <= details.Bounds.Width - 16 + 1);
        Assert.Equal(positive.Bounds.Width, negative.Bounds.Width, 1.0);
        Assert.Equal("POSITIVE REVIEWS", positive.FindControl<TextBlock>("ColumnHeading")!.Text);
        Assert.Equal("NEGATIVE REVIEWS", negative.FindControl<TextBlock>("ColumnHeading")!.Text);
        Assert.Equal(10, positive.FindControl<ItemsControl>("ReviewList")!.ItemCount);
        Assert.Equal(10, negative.FindControl<ItemsControl>("ReviewList")!.ItemCount);
        Assert.Contains(positive.GetVisualDescendants().OfType<DescriptionView>().First().GetVisualDescendants().OfType<SelectableTextBlock>(),
            x => x.Inlines!.OfType<Run>().Any(run => run.Text!.StartsWith("Positive 0 of page 1", StringComparison.Ordinal)));
        Assert.Contains(negative.GetVisualDescendants().OfType<DescriptionView>().First().GetVisualDescendants().OfType<SelectableTextBlock>(),
            x => x.Inlines!.OfType<Run>().Any(run => run.Text!.StartsWith("Negative 0 of page 1", StringComparison.Ordinal)));
        Assert.Contains(about.GetVisualDescendants().OfType<SelectableTextBlock>(),
            x => x.Inlines!.OfType<Run>().Any(run => run.Text!.StartsWith("About this", StringComparison.Ordinal)));
        Assert.Empty(details.GetVisualDescendants().OfType<ComboBox>());
        window.Close();
    }

    [AvaloniaFact]
    public void TurningOneColumnsPageShowsItFromTheTopOfTheReviewsAndLeavesTheOtherAlone()
    {
        Open();
        ShowDetails();
        DetailsView details = Details();
        ScrollViewer scroller = details.FindControl<ScrollViewer>("Scroller")!;
        scroller.ScrollToEnd();
        Dispatcher.UIThread.RunJobs();
        ReviewColumnView positive = details.FindControl<ReviewColumnView>("PositiveColumn")!;
        TextBlock heading = positive.FindControl<TextBlock>("ColumnHeading")!;
        Assert.True(Top(heading, scroller) < 0);

        PagerView pager = details.FindControl<ReviewColumnView>("NegativeColumn")!.FindControl<PagerView>("ReviewPager")!;
        ClickOn(pager.FindControl<Button>("NextPageButton")!);

        Assert.Equal("Page 2 of 3", pager.FindControl<TextBlock>("PageText")!.Text);
        Assert.Equal("Page 1 of 3", positive.FindControl<PagerView>("ReviewPager")!.FindControl<TextBlock>("PageText")!.Text);
        Assert.Equal(3, asked.Count);
        Assert.Equal(ReviewKind.Negative, Assert.Single(asked, x => x.Cursor == "2").Kind);
        Assert.InRange(Top(heading, scroller), -1, scroller.Bounds.Height);
        window.Close();
    }

    [AvaloniaFact]
    public void ALongReviewIsCutShortUntilItsButtonIsPressed()
    {
        Open();
        ShowDetails();
        DetailsView details = Details();
        Border body = details.GetVisualDescendants().OfType<Border>().First(x => x.Name == "ReviewBody");
        double cut = body.Bounds.Height;
        Button expand = details.GetVisualDescendants().OfType<Button>().First(x => x.Classes.Contains("expand") && x.IsVisible);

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

    private void ShowDetails()
    {
        library.Details!.ShowDetailsCommand.Execute(null);
        Dispatcher.UIThread.RunJobs();
    }

    private double Left(Control control, Visual within)
        => control.TranslatePoint(default, within)!.Value.X;

    private double Right(Control control, Visual within)
        => control.TranslatePoint(new(control.Bounds.Width, 0), within)!.Value.X;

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
