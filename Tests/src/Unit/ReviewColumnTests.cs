namespace Markwardt.SteamCurator.Tests;

public sealed class ReviewColumnTests
{
    private readonly Mock<ISteamStore> store = new();
    private readonly List<StoreReviewQuery> asked = [];
    private readonly ReviewColumn reviews;
    private Func<StoreReviewQuery, CancellationToken, Task<StoreReviewPage>> answer;

    public ReviewColumnTests()
    {
        answer = (query, _) => Task.FromResult(Page(query.Cursor is null ? 1 : int.Parse(query.Cursor, CultureInfo.InvariantCulture)));
        store.Setup(x => x.GetReviews(It.IsAny<StoreReviewQuery>(), It.IsAny<CancellationToken>()))
            .Returns((StoreReviewQuery query, CancellationToken cancellation) =>
            {
                asked.Add(query);
                return answer(query, cancellation);
            });
        reviews = new(620, ReviewKind.Positive, store.Object, Mock.Of<IImageLoader>(), Mock.Of<IVideoPlayer>());
    }

    [Fact]
    public async Task ShowsTheFirstPageOfItsVerdict()
    {
        await reviews.Load(TestContext.Current.CancellationToken);

        StoreReviewQuery query = Assert.Single(asked);
        Assert.Equal(new() { AppId = 620, Kind = ReviewKind.Positive, Count = 10 }, query);
        Assert.Equal(10, reviews.Items.Count);
        Assert.Equal("1,000", reviews.CountText);
        Assert.Equal("POSITIVE REVIEWS", reviews.Heading);
        Assert.True(reviews.IsPositive);
        Assert.Equal("Page 1 of 100", reviews.Pager.Text);
        Assert.False(reviews.IsLoading);
        Assert.False(reviews.IsEmpty);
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
        using ReviewColumn pictured = new(620, ReviewKind.Positive, store.Object, images.Object, Mock.Of<IVideoPlayer>());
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
    public async Task SaysWhenNoReviewMatches()
    {
        answer = (_, _) => Task.FromResult(new StoreReviewPage { Reviews = [], Cursor = "*" });

        await reviews.Load(TestContext.Current.CancellationToken);

        Assert.True(reviews.IsEmpty);
        Assert.Empty(reviews.CountText);
        Assert.Equal("No positive reviews.", reviews.EmptyText);
        Assert.False(reviews.Pager.IsNeeded);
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
        reviews.Pager.NextCommand.Execute(null);

        Assert.Single(asked);
    }

    [Fact]
    public async Task ReadsNothingMoreOnceDisposed()
    {
        await reviews.Load(TestContext.Current.CancellationToken);

        reviews.Dispose();
        reviews.Pager.NextCommand.Execute(null);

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
            Total = 1000
        };
}
