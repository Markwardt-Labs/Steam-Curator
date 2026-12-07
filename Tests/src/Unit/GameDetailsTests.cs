namespace Markwardt.SteamCurator.Tests;

public sealed class GameDetailsTests
{
    private readonly Mock<ISteamStore> store = new();
    private readonly Mock<IImageLoader> images = new();
    private readonly GameDetails details;
    private int backs;

    public GameDetailsTests()
    {
        store.Setup(x => x.GetReviews(It.IsAny<StoreReviewQuery>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new StoreReviewPage { Reviews = [] });
        details = new(Mock.Of<IGameEntry>(x => x.AppId == 620), store.Object, images.Object, new TagFilter(), Mock.Of<IVideoPlayer>(), "US", () => backs++);
    }

    [Fact]
    public void TheBackCommandLeavesTheScreen()
    {
        details.BackCommand.Execute(null);

        Assert.Equal(1, backs);
    }

    [Fact]
    public async Task FormatsWhatTheStoreSays()
    {
        Returns().ReturnsAsync(new StoreGameDetails
        {
            Game = new() { AppId = 620, Name = "Portal 2", ReviewPercent = 98, ReviewCount = 1000, ReviewLabel = "Very Positive" },
            Developers = ["Valve", "Other"],
            ReleaseDate = new DateTimeOffset(2011, 4, 19, 12, 0, 0, TimeSpan.Zero),
            BannerUrl = "banner"
        });

        await details.Load(TestContext.Current.CancellationToken);

        Assert.Equal("Very Positive (98% of 1,000 reviews positive)", details.RatingText);
        Assert.Equal("Valve, Other", details.DeveloperText);
        Assert.Equal("-", details.PublisherText);
        Assert.Equal("19 Apr 2011", details.ReleaseText);
        Assert.Equal("https://store.steampowered.com/app/620/", details.StoreUrl.AbsoluteUri);
        Assert.False(details.IsLoading);
        images.Verify(x => x.Load("banner", It.IsAny<CancellationToken>()));
    }

    [Fact]
    public async Task ShowsTheDiscountAndThePriceBeforeIt()
    {
        Returns().ReturnsAsync(new StoreGameDetails
        {
            Game = new() { AppId = 620, Name = "Portal 2" },
            Price = "$7.49",
            OriginalPrice = "$14.99",
            DiscountPercent = 50,
            DiscountEnds = new DateTimeOffset(2026, 12, 20, 12, 0, 0, TimeSpan.Zero)
        });

        await details.Load(TestContext.Current.CancellationToken);

        Assert.True(details.IsDiscounted);
        Assert.Equal("-50%", details.DiscountText);
        Assert.Equal("$7.49", details.PriceText);
        Assert.Equal("$14.99", details.OriginalPriceText);
        Assert.StartsWith("Sale ends ", details.DiscountEndText);
    }

    [Fact]
    public async Task WordsWhatTheGameOffers()
    {
        Returns().ReturnsAsync(new StoreGameDetails
        {
            Game = new() { AppId = 620, Name = "Portal 2" },
            Platforms = ["Windows", "Linux"],
            DeckStatus = "Verified",
            PlayerModes = ["Single-player", "Co-op"],
            Features = ["Steam Cloud", "Captions"],
            InterfaceLanguages = ["English", "French"],
            AudioLanguages = ["English"],
            SubtitleLanguages = ["French", "English"]
        });

        await details.Load(TestContext.Current.CancellationToken);

        Assert.Equal("Windows, Linux", details.PlatformsText);
        Assert.Equal("Verified", details.DeckText);
        Assert.Equal("Single-player, Co-op", details.PlayersText);
        Assert.Equal("Steam Cloud, Captions", details.FeaturesText);
        Assert.Equal("English, French", details.InterfaceLanguagesText);
        Assert.Equal("English", details.AudioLanguagesText);
        Assert.Empty(details.SubtitleLanguagesText);
    }

    [Fact]
    public async Task ShowsSubtitlesOnlyWhereTheyDifferFromTheText()
    {
        Returns().ReturnsAsync(new StoreGameDetails
        {
            Game = new() { AppId = 620, Name = "Portal 2" },
            InterfaceLanguages = ["English", "French"],
            SubtitleLanguages = ["English", "French", "German"]
        });

        await details.Load(TestContext.Current.CancellationToken);

        Assert.Equal("English, French, German", details.SubtitleLanguagesText);
    }

    [Fact]
    public async Task LeavesOutWhatTheStoreDoesNotSay()
    {
        Returns().ReturnsAsync(new StoreGameDetails { Game = new() { AppId = 620, Name = "Portal 2" } });

        await details.Load(TestContext.Current.CancellationToken);

        Assert.Empty(details.PlatformsText);
        Assert.Empty(details.DeckText);
        Assert.Empty(details.PlayersText);
        Assert.Empty(details.FeaturesText);
        Assert.Empty(details.InterfaceLanguagesText);
        Assert.Empty(details.AudioLanguagesText);
        Assert.Empty(details.SubtitleLanguagesText);
    }

    [Fact]
    public async Task ShowsNoDiscountForAFullPrice()
    {
        Returns().ReturnsAsync(new StoreGameDetails { Game = new() { AppId = 620, Name = "Portal 2" }, Price = "$14.99" });

        await details.Load(TestContext.Current.CancellationToken);

        Assert.False(details.IsDiscounted);
        Assert.Empty(details.DiscountText);
        Assert.Empty(details.OriginalPriceText);
        Assert.Empty(details.DiscountEndText);
    }

    [Fact]
    public void OpensOnTheOverviewAndSwitchesBetweenTheTabs()
    {
        Assert.True(details.IsOverviewShown);
        Assert.False(details.IsDetailsShown);

        details.ShowDetailsCommand.Execute(null);

        Assert.True(details.IsDetailsShown);
        Assert.False(details.IsOverviewShown);

        details.ShowOverviewCommand.Execute(null);

        Assert.True(details.IsOverviewShown);
    }

    [Fact]
    public async Task SaysWhenTheGameHasNoStorePage()
    {
        await details.Load(TestContext.Current.CancellationToken);

        Assert.NotNull(details.ErrorMessage);
        Assert.False(details.IsLoading);
    }

    [Fact]
    public async Task ShowsFailures()
    {
        Returns().ThrowsAsync(new SteamStoreException("Busy."));

        await details.Load(TestContext.Current.CancellationToken);

        Assert.Equal("Busy.", details.ErrorMessage);
        Assert.False(details.IsLoading);
    }

    [Fact]
    public async Task ShowsTheStoresMediaUntilClosed()
    {
        Returns().ReturnsAsync(new StoreGameDetails
        {
            Game = new() { AppId = 620, Name = "Portal 2" },
            Media = [new() { ThumbnailUrl = "small", ImageUrl = "large" }]
        });
        await details.Load(TestContext.Current.CancellationToken);

        Assert.Equal("large", Assert.Single(details.Gallery!.Items).Media.ImageUrl);
        images.Verify(x => x.LoadThumbnail("small", It.IsAny<int>(), It.IsAny<CancellationToken>()));

        details.Close();

        Assert.Null(details.Gallery);
    }

    [Fact]
    public async Task HasNoGalleryForAGameWithoutMedia()
    {
        Returns().ReturnsAsync(new StoreGameDetails { Game = new() { AppId = 620, Name = "Portal 2" } });

        await details.Load(TestContext.Current.CancellationToken);

        Assert.Null(details.Gallery);
    }

    [Fact]
    public async Task ShowsReviewsEvenForAGameWithoutAStorePage()
    {
        store.Setup(x => x.GetReviews(It.Is<StoreReviewQuery>(q => q.AppId == 620), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new StoreReviewPage
            {
                Reviews = [new() { SteamId = "7", Text = "Good.", Language = "english", IsPositive = true, Created = DateTimeOffset.UnixEpoch, Updated = DateTimeOffset.UnixEpoch }],
                Total = 1
            });

        await details.Load(TestContext.Current.CancellationToken);

        Assert.Single(details.Reviews.Positive.Items);
        Assert.Single(details.Reviews.Negative.Items);

        details.Close();

        Assert.Empty(details.Reviews.Positive.Items);
        Assert.Empty(details.Reviews.Negative.Items);
    }

    private ISetup<ISteamStore, Task<StoreGameDetails?>> Returns()
        => store.Setup(x => x.GetDetails(620, "US", It.IsAny<CancellationToken>()));
}
