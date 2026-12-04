namespace Markwardt.SteamCurator.Tests;

public sealed class ImageLoaderTests
{
    private readonly Mock<IPictureCache> cache = new();
    private readonly FakeHttp http = new(_ => (HttpStatusCode.OK, "picture"));
    private readonly ImageLoader loader;

    public ImageLoaderTests()
    {
        cache.SetupGet(x => x.Account).Returns("user");
        cache.Setup(x => x.Load(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<CancellationToken>())).ReturnsAsync((byte[]?)null);
        loader = new(new HttpClient(http), new PictureDecoder(), cache.Object);
    }

    [AvaloniaFact]
    public async Task ADownloadedPictureIsKeptForTheAccountItWasAskedForBy()
    {
        Assert.NotNull(await loader.LoadThumbnail("https://example/a", 240, TestContext.Current.CancellationToken));

        Assert.Single(http.Requests);
        cache.Verify(x => x.Save("user", "https://example/a", It.Is<ReadOnlyMemory<byte>>(data => data.Length == 7), It.IsAny<CancellationToken>()));
    }

    [AvaloniaFact]
    public async Task AKeptPictureIsNotDownloadedAgain()
    {
        cache.Setup(x => x.Load("user", "https://example/a", It.IsAny<CancellationToken>())).ReturnsAsync([1, 2, 3]);

        Assert.NotNull(await loader.Load("https://example/a", TestContext.Current.CancellationToken));

        Assert.Empty(http.Requests);
        cache.Verify(x => x.Save(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<ReadOnlyMemory<byte>>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [AvaloniaFact]
    public async Task WithNoAccountNothingIsKept()
    {
        cache.SetupGet(x => x.Account).Returns((string?)null);

        Assert.NotNull(await loader.Load("https://example/a", TestContext.Current.CancellationToken));

        cache.VerifyGet(x => x.Account);
        cache.VerifyNoOtherCalls();
    }

    [AvaloniaFact]
    public async Task APictureThatCannotBeHadIsNeitherReturnedNorKept()
    {
        ImageLoader failing = new(new HttpClient(new FakeHttp(_ => (HttpStatusCode.NotFound, string.Empty))), new PictureDecoder(), cache.Object);

        Assert.Null(await failing.Load("https://example/a", TestContext.Current.CancellationToken));

        cache.Verify(x => x.Save(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<ReadOnlyMemory<byte>>(), It.IsAny<CancellationToken>()), Times.Never);
    }
}
