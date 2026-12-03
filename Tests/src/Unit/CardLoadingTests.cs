namespace Markwardt.SteamCurator.Tests;

public sealed class CardLoadingTests
{
    private readonly Mock<ISteamStore> store = new();
    private readonly Mock<IImageLoader> images = new();
    private readonly List<uint[]> asked = [];
    private readonly ConcurrentQueue<(string Url, TaskCompletionSource<Bitmap?> Download)> downloads = new();
    private readonly CardPage page;

    public CardLoadingTests()
    {
        store.Setup(x => x.GetCards(It.IsAny<IReadOnlyCollection<uint>>(), "US", It.IsAny<CancellationToken>()))
            .Callback((IReadOnlyCollection<uint> ids, string _, CancellationToken _) => asked.Add([.. ids]))
            .ReturnsAsync((IReadOnlyCollection<uint> ids, string _, CancellationToken _) => ids.Select(Details).ToList());
        images.Setup(x => x.Load(It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .Returns((string url, CancellationToken cancellation) => Download(url, cancellation));
        images.Setup(x => x.LoadThumbnail(It.IsAny<string>(), It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .Returns((string url, int _, CancellationToken cancellation) => Download(url, cancellation));
        page = new(store.Object, images.Object);
    }

    [Fact]
    public void ACardIsLoadingUntilTheLastOfItsPicturesHasArrived()
    {
        Show(1);
        IGameCard card = page.Cards[0];

        Assert.Equal(["1 header", "1 a", "1 b", "1 c"], Urls());
        Assert.True(card.IsLoading);
        Assert.Empty(card.Description);

        Arrive("1 header", "1 a", "1 c");
        Assert.True(card.IsLoading);

        // A picture that cannot be had does not keep the card waiting.
        Arrive("1 b");
        Assert.False(card.IsLoading);
        Assert.Equal("About 1", card.Description);
        Assert.True(page.Loading.IsCompleted);
    }

    [Fact]
    public async Task PicturesAreDownloadedForTheFirstCardsFirst()
    {
        Show(1, 2, 3, 4, 5);

        Assert.Equal([1, 2, 3], Games());

        // A later card finishing first lets the next one start, and no further.
        Arrive(CardUrls(2));
        await Started(16);
        Assert.Equal([1, 2, 3, 4], Games());
        Assert.Equal([true, false, true, true, true], page.Cards.Select(x => x.IsLoading));

        Arrive(CardUrls(1));
        await Started(20);
        Assert.Equal([1, 2, 3, 4, 5], Games());
    }

    [Fact]
    public void TheStoreIsAskedAboutTheFirstCardsOnTheirOwn()
    {
        Show(1, 2, 3, 4, 5);

        Assert.Equal([[1, 2, 3], [4, 5]], asked);
    }

    [Fact]
    public async Task TheFirstCardsDoNotWaitForWhatTheStoreSaysAboutTheRest()
    {
        TaskCompletionSource<IReadOnlyList<StoreGameDetails>> rest = new();
        store.Setup(x => x.GetCards(It.Is<IReadOnlyCollection<uint>>(ids => ids.Contains(4u)), "US", It.IsAny<CancellationToken>()))
            .Returns(rest.Task);
        Show(1, 2, 3, 4);

        Arrive([.. CardUrls(1), .. CardUrls(2), .. CardUrls(3)]);
        Assert.Equal([false, false, false, true], page.Cards.Select(x => x.IsLoading));

        rest.SetResult([Details(4)]);
        await Started(16);
        Arrive(CardUrls(4));
        await page.Loading;
        Assert.False(page.Cards[3].IsLoading);
    }

    [Fact]
    public async Task AnotherPageDoesNotWaitForTheOneLeft()
    {
        Show(1, 2, 3, 4);

        Show(5, 6, 7);

        await Started(24);
        Assert.Equal([1, 2, 3, 5, 6, 7], Games());
    }

    [Fact]
    public async Task ACardTheStoreCannotBeAskedAboutShowsWhatIsKnownAndLoadsAgainOnRetrying()
    {
        TaskCompletionSource<IReadOnlyList<StoreGameDetails>> again = new();
        store.SetupSequence(x => x.GetCards(It.IsAny<IReadOnlyCollection<uint>>(), "US", It.IsAny<CancellationToken>()))
            .ThrowsAsync(new SteamStoreException("Busy."))
            .Returns(again.Task);

        Show(1);
        Assert.False(page.Cards[0].IsLoading);
        Assert.Equal("Busy.", page.ErrorMessage);
        Assert.Empty(downloads);

        page.RetryCommand.Execute(null);
        Assert.True(page.Cards[0].IsLoading);

        again.SetResult([Details(1)]);
        await Started(4);
        Arrive(CardUrls(1));
        await page.Loading;
        Assert.False(page.Cards[0].IsLoading);
        Assert.Equal("About 1", page.Cards[0].Description);
    }

    private StoreGameDetails Details(uint appId)
        => new()
        {
            Game = new() { AppId = appId, Name = $"Game {appId}" },
            ShortDescription = $"About {appId}",
            HeaderUrl = $"{appId} header",
            ScreenshotUrls = [$"{appId} a", $"{appId} b", $"{appId} c"]
        };

    private Task<Bitmap?> Download(string url, CancellationToken cancellation)
    {
        TaskCompletionSource<Bitmap?> download = new();
        cancellation.Register(() => download.TrySetCanceled(cancellation));
        downloads.Enqueue((url, download));
        return download.Task;
    }

    private void Show(params uint[] appIds)
        => page.Show(appIds.Select(Entry).ToList(), "US", true);

    private (IGameEntry, string) Entry(uint appId)
    {
        Mock<IGameEntry> entry = new();
        entry.SetupGet(x => x.AppId).Returns(appId);
        return (entry.Object, string.Empty);
    }

    // A card that waited for its turn is not resumed within the call that gave it.
    private async Task Started(int count)
    {
        for (int attempt = 0; attempt < 500 && downloads.Count < count; attempt++)
        {
            await Task.Delay(10, TestContext.Current.CancellationToken);
        }

        Assert.Equal(count, downloads.Count);
    }

    // Without a picture, which a test has no need of, and which a download that failed has none of either.
    private void Arrive(params string[] urls)
    {
        foreach (string url in urls)
        {
            downloads.Single(x => x.Url == url).Download.SetResult(null);
        }
    }

    private string[] CardUrls(uint appId)
        => [$"{appId} header", $"{appId} a", $"{appId} b", $"{appId} c"];

    private string[] Urls()
        => [.. downloads.Select(x => x.Url)];

    private uint[] Games()
        => [.. downloads.Select(x => uint.Parse(x.Url.Split(' ')[0], CultureInfo.InvariantCulture)).Distinct()];
}
