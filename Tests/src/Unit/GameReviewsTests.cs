namespace Markwardt.SteamCurator.Tests;

public sealed class GameReviewsTests
{
    private readonly Mock<ISteamStore> store = new();
    private readonly List<StoreReviewQuery> asked = [];
    private readonly GameReviews reviews;
    private Func<StoreReviewQuery, CancellationToken, Task<StoreReviewPage>> answer;

    public GameReviewsTests()
    {
        answer = (query, _) => Task.FromResult(Page(query.Cursor is null ? 1 : int.Parse(query.Cursor, CultureInfo.InvariantCulture)));
        store.Setup(x => x.GetReviews(It.IsAny<StoreReviewQuery>(), It.IsAny<CancellationToken>()))
            .Returns((StoreReviewQuery query, CancellationToken cancellation) =>
            {
                asked.Add(query);
                return answer(query, cancellation);
            });
        reviews = new(620, store.Object, Mock.Of<IImageLoader>(), Mock.Of<IVideoPlayer>());
    }

    [Fact]
    public async Task ShowsTheFirstPageOfTheMostHelpful()
    {
        await reviews.Load(TestContext.Current.CancellationToken);

        StoreReviewQuery query = Assert.Single(asked);
        Assert.Equal(new() { AppId = 620, Count = 10 }, query);
        Assert.Equal(10, reviews.Items.Count);
        Assert.Equal("Very Positive: 90% of 1,000 matching reviews are positive", reviews.Summary);
        Assert.Equal("Page 1 of 100", reviews.Pager.Text);
        Assert.False(reviews.IsLoading);
        Assert.False(reviews.IsEmpty);
        Assert.False(reviews.IsFiltered);
        Assert.Null(reviews.ErrorMessage);
    }

    [Fact]
    public async Task GoesOnFromThePageBeforeAndReadsNoPageTwice()
    {
        int turns = 0;
        reviews.Turned += () => turns++;
        await reviews.Load(TestContext.Current.CancellationToken);

        reviews.Pager.NextCommand.Execute(null);
        reviews.Pager.NextCommand.Execute(null);
        reviews.Pager.PreviousCommand.Execute(null);
        reviews.Pager.NextCommand.Execute(null);
        reviews.Pager.FirstCommand.Execute(null);

        Assert.Equal([null, "2", "3"], asked.Select(x => x.Cursor));
        Assert.Equal("Page 1 of 100", reviews.Pager.Text);
        Assert.Equal(5, turns);
    }

    [Fact]
    public async Task EndsAtThePageThatLeadsNowhereWhateverTheCountSaid()
    {
        answer = (query, _) => Task.FromResult(query.Cursor is null ? Page(1) : new StoreReviewPage { Reviews = [], Cursor = query.Cursor, Total = 1000 });
        await reviews.Load(TestContext.Current.CancellationToken);

        reviews.Pager.NextCommand.Execute(null);

        Assert.Equal("Page 1 of 1", reviews.Pager.Text);
        Assert.Equal(10, reviews.Items.Count);
        Assert.False(reviews.Pager.NextCommand.CanExecute(null));
        Assert.False(reviews.IsEmpty);
        Assert.False(reviews.IsLoading);
    }

    [Fact]
    public async Task OffersAFurtherPageWhileTheStoreHasMoreThanItsShortPagesAddUpTo()
    {
        answer = (query, _) =>
        {
            StoreReviewPage page = Page(query.Cursor is null ? 1 : 2);
            return Task.FromResult(page with { Reviews = [page.Reviews[0]], Total = 5 });
        };
        await reviews.Load(TestContext.Current.CancellationToken);

        Assert.Equal("Page 1 of 2", reviews.Pager.Text);

        reviews.Pager.NextCommand.Execute(null);

        Assert.Equal("Page 2 of 3", reviews.Pager.Text);
    }

    [Fact]
    public async Task DownloadsAReviewsPicturesEachTimeItsPageIsShown()
    {
        Mock<IImageLoader> images = new();
        using GameReviews pictured = new(620, store.Object, images.Object, Mock.Of<IVideoPlayer>());
        string picture = "https://shared.akamai.steamstatic.com/a.png";
        answer = (query, _) =>
        {
            StoreReviewPage page = Page(query.Cursor is null ? 1 : 2);
            return Task.FromResult(query.Cursor is null ? page with { Reviews = [page.Reviews[0] with { Text = $"[img]{picture}[/img]" }] } : page);
        };
        await pictured.Load(TestContext.Current.CancellationToken);

        pictured.Pager.NextCommand.Execute(null);
        pictured.Pager.PreviousCommand.Execute(null);

        Assert.Equal(2, images.Invocations.Count);
    }

    [Fact]
    public async Task ReadsFromTheStartForEachChoiceAndResetsThem()
    {
        await reviews.Load(TestContext.Current.CancellationToken);
        reviews.Pager.NextCommand.Execute(null);

        reviews.SortIndex = 1;
        reviews.KindIndex = 2;
        reviews.PeriodIndex = 1;
        reviews.PlaytimeIndex = 2;
        reviews.PurchaseIndex = 1;
        reviews.LanguageIndex = 1;
        reviews.IsSteamDeckOnly = true;
        reviews.IncludesOffTopic = true;

        StoreReviewQuery query = asked[^1];
        Assert.Equal(10, asked.Count);
        Assert.Null(query.Cursor);
        Assert.Equal(ReviewSort.Recent, query.Sort);
        Assert.Equal(ReviewKind.Negative, query.Kind);
        Assert.InRange(query.Since!.Value, DateTimeOffset.UtcNow.AddDays(-30.1), DateTimeOffset.UtcNow.AddDays(-29.9));
        Assert.Equal((2, 10), (query.MinimumHours, query.MaximumHours));
        Assert.Equal(ReviewPurchase.All, query.Purchase);
        Assert.True(query.IsAllLanguages);
        Assert.True(query.IsSteamDeckOnly);
        Assert.True(query.IncludesOffTopic);
        Assert.True(reviews.IsFiltered);
        Assert.StartsWith("Page 1 of", reviews.Pager.Text);

        reviews.ResetCommand.Execute(null);

        Assert.Equal(new() { AppId = 620, Count = 10, Sort = ReviewSort.Recent }, asked[^1]);
        Assert.False(reviews.IsFiltered);
        Assert.Equal(1, reviews.SortIndex);
        Assert.Equal(0, reviews.KindIndex);
    }

    [Fact]
    public async Task IgnoresAChoiceOfNothingAndTheSameChoiceAgain()
    {
        await reviews.Load(TestContext.Current.CancellationToken);

        reviews.SortIndex = -1;
        reviews.KindIndex = 0;
        reviews.IsSteamDeckOnly = false;

        Assert.Single(asked);
        Assert.Equal(0, reviews.SortIndex);
    }

    [Fact]
    public async Task SaysWhenNoReviewMatches()
    {
        answer = (_, _) => Task.FromResult(new StoreReviewPage { Reviews = [], Cursor = "*", ScoreLabel = "No user reviews" });

        await reviews.Load(TestContext.Current.CancellationToken);

        Assert.True(reviews.IsEmpty);
        Assert.Empty(reviews.Summary);
        Assert.False(reviews.Pager.IsNeeded);
    }

    [Fact]
    public async Task OnlyCountsMatchesWhereTheStoreGivesNoVerdict()
    {
        answer = (_, _) => Task.FromResult(Page(1) with { ScoreLabel = null, Positive = 0, Negative = 0, Total = 1234 });

        await reviews.Load(TestContext.Current.CancellationToken);

        Assert.Equal("1,234 matching reviews", reviews.Summary);
    }

    [Fact]
    public async Task KeepsTheShownPageWhenTheNextCannotBeReadAndTriesAgain()
    {
        await reviews.Load(TestContext.Current.CancellationToken);
        Func<StoreReviewQuery, CancellationToken, Task<StoreReviewPage>> working = answer;
        answer = (_, _) => Task.FromException<StoreReviewPage>(new SteamStoreException("Busy."));

        reviews.Pager.NextCommand.Execute(null);

        Assert.Equal("Busy.", reviews.ErrorMessage);
        Assert.Equal("Page 1 of 100", reviews.Pager.Text);
        Assert.Equal(10, reviews.Items.Count);
        Assert.False(reviews.IsLoading);

        answer = working;
        reviews.RetryCommand.Execute(null);

        Assert.Null(reviews.ErrorMessage);
        Assert.Equal("Page 2 of 100", reviews.Pager.Text);
    }

    [Fact]
    public async Task TriesTheFirstPageAgain()
    {
        Func<StoreReviewQuery, CancellationToken, Task<StoreReviewPage>> working = answer;
        answer = (_, _) => Task.FromException<StoreReviewPage>(new SteamStoreException("Busy."));
        await reviews.Load(TestContext.Current.CancellationToken);

        Assert.Equal("Busy.", reviews.ErrorMessage);
        Assert.Empty(reviews.Items);

        answer = working;
        reviews.RetryCommand.Execute(null);

        Assert.Equal(10, reviews.Items.Count);
        Assert.Null(reviews.ErrorMessage);
    }

    [Fact]
    public async Task DropsAnAnswerToAChoiceSinceChanged()
    {
        TaskCompletionSource<StoreReviewPage> slow = new();
        List<CancellationToken> tokens = [];
        answer = (query, cancellation) =>
        {
            tokens.Add(cancellation);
            return query.Kind == ReviewKind.All ? slow.Task : Task.FromResult(Page(1) with { Total = 20 });
        };
        Task first = reviews.Load(TestContext.Current.CancellationToken);

        Assert.True(reviews.IsLoading);

        reviews.KindIndex = 1;
        slow.SetResult(Page(1));
        await first;

        Assert.True(tokens[0].IsCancellationRequested);
        Assert.Equal("Page 1 of 2", reviews.Pager.Text);
        Assert.False(reviews.IsLoading);
    }

    [Fact]
    public async Task TurningBackDropsThePageStillOnItsWay()
    {
        TaskCompletionSource<StoreReviewPage> slow = new();
        Func<StoreReviewQuery, CancellationToken, Task<StoreReviewPage>> working = answer;
        answer = (query, cancellation) => query.Cursor == "3" ? slow.Task : working(query, cancellation);
        await reviews.Load(TestContext.Current.CancellationToken);
        reviews.Pager.NextCommand.Execute(null);
        reviews.Pager.NextCommand.Execute(null);

        Assert.False(reviews.Pager.NextCommand.CanExecute(null));

        reviews.Pager.PreviousCommand.Execute(null);
        slow.SetResult(Page(3));

        Assert.Equal("Page 1 of 100", reviews.Pager.Text);
        Assert.False(reviews.IsLoading);
        Assert.True(reviews.Pager.NextCommand.CanExecute(null));
    }

    [Fact]
    public async Task ReadsNothingMoreOnceAbandoned()
    {
        using CancellationTokenSource screen = new();
        await reviews.Load(screen.Token);

        await screen.CancelAsync();
        reviews.KindIndex = 1;

        Assert.Single(asked);
    }

    [Fact]
    public async Task ReadsNothingMoreOnceDisposed()
    {
        await reviews.Load(TestContext.Current.CancellationToken);

        reviews.Dispose();
        reviews.KindIndex = 1;

        Assert.Single(asked);
        Assert.Empty(reviews.Items);
    }

    // A full page that leads to the one numbered after it.
    private StoreReviewPage Page(int number)
        => new()
        {
            Reviews = Enumerable.Range(0, 10)
                .Select(x => new StoreReview
                {
                    SteamId = $"{number}{x}",
                    Text = $"Review {x} of page {number}",
                    Language = "english",
                    IsPositive = true,
                    Created = DateTimeOffset.UnixEpoch,
                    Updated = DateTimeOffset.UnixEpoch
                })
                .ToList(),
            Cursor = (number + 1).ToString(CultureInfo.InvariantCulture),
            Total = 1000,
            ScoreLabel = "Very Positive",
            Positive = 900,
            Negative = 100
        };
}
