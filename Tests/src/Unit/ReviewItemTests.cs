namespace Markwardt.SteamCurator.Tests;

public sealed class ReviewItemTests
{
    private readonly DateTimeOffset written = new(2025, 3, 3, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public void WordsAPlainReview()
    {
        using ReviewItem item = Create(Review("Good.") with { PlayedMinutes = 90, PlayedMinutesAtReview = 90, ReviewerReviews = 1 });

        Assert.Equal("Recommended", item.Verdict);
        Assert.Equal("1.5 hrs on record", item.PlayedText);
        Assert.Equal("Posted 3 Mar 2025", item.DateText);
        Assert.Equal("1 review by this user", item.VotesText);
        Assert.Empty(item.Badges);
        Assert.Null(item.Response);
        Assert.False(item.IsLong);
        Assert.Equal(double.PositiveInfinity, item.BodyHeight);
        Assert.Equal("https://steamcommunity.com/profiles/7/recommended/620/", item.Url.AbsoluteUri);
    }

    [Fact]
    public void WordsEverythingThereIsToSay()
    {
        using ReviewItem item = Create(Review("Bad.") with
        {
            IsPositive = false,
            Language = "schinese",
            Updated = written.AddDays(40),
            PlayedMinutes = 75000,
            PlayedMinutesAtReview = 60,
            HelpfulVotes = 1234,
            FunnyVotes = 1,
            Comments = 2,
            IsSteamPurchase = false,
            IsReceivedForFree = true,
            IsEarlyAccess = true,
            IsRefunded = true,
            IsSteamDeck = true,
            Response = "Sorry.",
            Responded = written.AddDays(2)
        });

        Assert.Equal("Not recommended", item.Verdict);
        Assert.Equal("1,250.0 hrs on record (1.0 hrs at review time)", item.PlayedText);
        Assert.Equal("Posted 3 Mar 2025, edited 12 Apr 2025", item.DateText);
        Assert.Equal("1,234 found this helpful · 1 found this funny · 2 comments", item.VotesText);
        Assert.Equal(
            ["Early access review", "Not bought on Steam", "Received for free", "Refunded", "Played mostly on Steam Deck", "Simplified Chinese"],
            item.Badges);
        Assert.NotNull(item.Response);
        Assert.Equal("DEVELOPER RESPONSE, 5 Mar 2025", item.ResponseHeading);
    }

    [Theory]
    [InlineData(801, 0)]
    [InlineData(1, 8)]
    public void CutsALongReviewShortUntilAskedFor(int length, int lines)
    {
        using ReviewItem item = Create(Review(new string('a', length) + new string('\n', lines) + "end"));

        Assert.True(item.IsLong);
        Assert.Equal("Show more", item.ExpandText);
        Assert.True(double.IsFinite(item.BodyHeight));

        item.ExpandCommand.Execute(null);

        Assert.Equal("Show less", item.ExpandText);
        Assert.Equal(double.PositiveInfinity, item.BodyHeight);
    }

    [Fact]
    public void KeepsOtherSitesLinksFromBeingFollowed()
    {
        using ReviewItem item = Create(Review("[url=https://example.com]free keys[/url]"));

        DescriptionText text = Assert.IsType<DescriptionText>(Assert.Single(item.Body.Blocks));
        Assert.Null(Assert.Single(text.Spans).Link);
    }

    private ReviewItem Create(StoreReview review)
        => new(620, review, Mock.Of<IImageLoader>(), Mock.Of<IVideoPlayer>());

    private StoreReview Review(string text)
        => new() { SteamId = "7", Text = text, Language = "english", IsPositive = true, Created = written, Updated = written, IsSteamPurchase = true };
}
