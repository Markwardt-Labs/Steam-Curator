namespace Markwardt.SteamCurator.Tests;

public sealed class GameReviewsTests
{
    private readonly Mock<ISteamStore> store = new();
    private readonly List<StoreReviewQuery> asked = [];
    private readonly GameReviews reviews;

    public GameReviewsTests()
    {
        store.Setup(x => x.GetReviews(It.IsAny<StoreReviewQuery>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((StoreReviewQuery query, CancellationToken _) =>
            {
                asked.Add(query);
                return Page(query.Kind);
            });
        reviews = new(620, store.Object, Mock.Of<IImageLoader>(), Mock.Of<IVideoPlayer>());
    }

    [Fact]
    public async Task ReadsThePositiveAndTheNegativeReviewsApart()
    {
        await reviews.Load(TestContext.Current.CancellationToken);

        Assert.Equal([ReviewKind.Positive, ReviewKind.Negative], asked.Select(x => x.Kind).Order());
        Assert.All(asked, x => Assert.Null(x.Cursor));
        Assert.All(reviews.Positive.Items, x => Assert.True(x.IsRecommended));
        Assert.All(reviews.Negative.Items, x => Assert.False(x.IsRecommended));
        Assert.Equal(3, reviews.Positive.Items.Count);
        Assert.Equal(2, reviews.Negative.Items.Count);
        Assert.Equal("NEGATIVE REVIEWS", reviews.Negative.Heading);
        Assert.Equal("No negative reviews.", reviews.Negative.EmptyText);
    }

    [Fact]
    public async Task TurnsEachColumnApartFromTheOther()
    {
        int turns = 0;
        reviews.Turned += () => turns++;
        await reviews.Load(TestContext.Current.CancellationToken);

        reviews.Negative.Pager.NextCommand.Execute(null);

        Assert.Equal("Page 1 of 1", reviews.Positive.Pager.Text);
        Assert.Equal(1, turns);
        Assert.Equal("2", asked[^1].Cursor);
        Assert.Equal(ReviewKind.Negative, asked[^1].Kind);
    }

    [Fact]
    public async Task ReadsNothingMoreOnceDisposed()
    {
        await reviews.Load(TestContext.Current.CancellationToken);

        reviews.Dispose();
        reviews.Negative.Pager.NextCommand.Execute(null);

        Assert.Equal(2, asked.Count);
        Assert.Empty(reviews.Positive.Items);
        Assert.Empty(reviews.Negative.Items);
    }

    private StoreReviewPage Page(ReviewKind kind)
        => new()
        {
            Reviews = Enumerable.Range(0, kind == ReviewKind.Positive ? 3 : 2)
                .Select(x => new StoreReview
                {
                    SteamId = $"{kind}{x}",
                    Text = $"Review {x}",
                    Language = "english",
                    IsPositive = kind == ReviewKind.Positive,
                    Created = DateTimeOffset.UnixEpoch,
                    Updated = DateTimeOffset.UnixEpoch
                })
                .ToList(),
            Cursor = "2",
            Total = kind == ReviewKind.Positive ? 3 : 25
        };
}
