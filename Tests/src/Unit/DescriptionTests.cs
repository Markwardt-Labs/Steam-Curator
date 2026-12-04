namespace Markwardt.SteamCurator.Tests;

public sealed class DescriptionTests
{
    private readonly Mock<IImageLoader> images = new();
    private readonly Mock<IVideoPlayer> videos = new();
    private readonly Mock<IVideoPlayback> playback = new();

    public DescriptionTests()
    {
        playback.SetupAllProperties();
        videos.Setup(x => x.Play("clip")).Returns(playback.Object);
    }

    [Fact]
    public void FindsThePicturesWhereverTheyAre()
    {
        DescriptionMedia Media(string url)
            => new() { ImageUrl = url };

        using Description description = Create(
            Media("a"),
            new DescriptionGroup { Kind = DescriptionGroupKind.Paragraph, Blocks = [Media("b")] },
            new DescriptionList { IsOrdered = false, Items = [[Media("c")]] },
            new DescriptionTable { Rows = [[new() { IsHeader = false, Blocks = [Media("d")] }]] },
            Media("a"));

        Assert.Equal(["a", "b", "c", "d", "a"], description.Pictures.Select(x => x.Media.ImageUrl));
        Assert.All(description.Pictures, x => Assert.Same(x, description.Picture(x.Media)));
    }

    [Fact]
    public void AClipPlaysSilentlyOverAndOverWhileItIsInView()
    {
        using Description description = Create(new DescriptionMedia { ImageUrl = "poster", VideoUrl = "clip" });
        IDescriptionPicture picture = description.Pictures.Single();
        videos.Verify(x => x.Play(It.IsAny<string>()), Times.Never);

        picture.IsInView = true;
        picture.IsInView = true;

        videos.Verify(x => x.Play("clip"), Times.Once);
        playback.VerifySet(x => x.Volume = 0);
        description.Update();
        playback.Verify(x => x.Seek(It.IsAny<TimeSpan>()), Times.Never);

        playback.SetupGet(x => x.IsEnded).Returns(true);
        description.Update();
        playback.Verify(x => x.Seek(TimeSpan.Zero));

        picture.IsInView = false;
        playback.Verify(x => x.Dispose(), Times.Once);
        Assert.False(picture.IsMissing);
    }

    [Fact]
    public async Task AClipThatCannotBePlayedIsNotTriedAgain()
    {
        playback.SetupGet(x => x.Error).Returns("No codec.");
        using Description description = Create(new DescriptionMedia { ImageUrl = null, VideoUrl = "clip" });
        IDescriptionPicture picture = description.Pictures.Single();
        await description.Load(TestContext.Current.CancellationToken);
        Assert.False(picture.IsMissing);

        picture.IsInView = true;
        description.Update();
        picture.IsInView = false;
        picture.IsInView = true;

        videos.Verify(x => x.Play("clip"), Times.Once);
        Assert.True(picture.IsMissing);
    }

    [Fact]
    public async Task APictureThatCannotBeHadIsLeftOut()
    {
        videos.Setup(x => x.Play("clip")).Throws(new VideoException("No GStreamer."));
        using Description description = Create(new DescriptionMedia { ImageUrl = "gone" }, new DescriptionMedia { ImageUrl = "gone", VideoUrl = "clip" });
        Assert.All(description.Pictures, x => Assert.False(x.IsMissing));

        await description.Load(TestContext.Current.CancellationToken);
        description.Pictures[1].IsInView = true;

        Assert.All(description.Pictures, x => Assert.True(x.IsMissing));
        images.Verify(x => x.Load("gone", It.IsAny<CancellationToken>()), Times.Exactly(2));
    }

    [Fact]
    public void NothingPlaysOnceDisposed()
    {
        Description description = Create(new DescriptionMedia { ImageUrl = null, VideoUrl = "clip" });
        description.Pictures.Single().IsInView = true;

        description.Dispose();
        description.Pictures.Single().IsInView = false;
        description.Pictures.Single().IsInView = true;

        videos.Verify(x => x.Play("clip"), Times.Once);
        playback.Verify(x => x.Dispose(), Times.Once);
    }

    private Description Create(params DescriptionBlock[] blocks)
        => new(blocks, images.Object, videos.Object);
}
