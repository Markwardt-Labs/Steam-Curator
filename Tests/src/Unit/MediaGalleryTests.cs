namespace Markwardt.SteamCurator.Tests;

public sealed class MediaGalleryTests
{
    private readonly Mock<IImageLoader> images = new();
    private readonly Mock<IVideoPlayer> player = new();
    private readonly Mock<IVideoPlayback> playback = new();

    public MediaGalleryTests()
    {
        player.SetupAllProperties();
        player.Object.Volume = 1;
        playback.SetupAllProperties();
        player.Setup(x => x.Play("video")).Returns(playback.Object);
    }

    [Fact]
    public void CyclesBothWaysRoundEverything()
    {
        using MediaGallery gallery = Create(Video(), Screenshot("a"), Screenshot("b"));
        Assert.Equal("1 of 3  -  Launch", gallery.Caption);
        Assert.True(gallery.IsVideo);

        gallery.NextCommand.Execute(null);

        Assert.Equal("2 of 3", gallery.Caption);
        Assert.Equal("Screenshot 1", gallery.Selected!.Name);
        Assert.False(gallery.IsVideo);

        gallery.PreviousCommand.Execute(null);
        gallery.PreviousCommand.Execute(null);

        Assert.Equal("Screenshot 2", gallery.Selected!.Name);

        gallery.NextCommand.Execute(null);

        Assert.Equal("1 of 3  -  Launch", gallery.Caption);
    }

    [Fact]
    public void HasNowhereToGoFromTheOnlyOne()
    {
        using MediaGallery gallery = Create(Screenshot("a"));

        Assert.False(gallery.NextCommand.CanExecute(null));
        Assert.False(gallery.PreviousCommand.CanExecute(null));
    }

    [Fact]
    public async Task ShowsTheFullPictureOfTheOneChosen()
    {
        using MediaGallery gallery = Create(Screenshot("a"), Screenshot("b"));

        gallery.Selected = gallery.Items[1];
        await gallery.Loading;

        images.Verify(x => x.LoadThumbnail("b", 1280, It.IsAny<CancellationToken>()));
    }

    [Fact]
    public async Task DownloadsEveryThumbnail()
    {
        using MediaGallery gallery = Create(Enumerable.Range(1, 8).Select(x => Screenshot($"{x}")).ToArray());

        await gallery.LoadThumbnails(TestContext.Current.CancellationToken);

        images.Verify(x => x.LoadThumbnail(It.IsAny<string>(), 160, It.IsAny<CancellationToken>()), Times.Exactly(8));
    }

    [Fact]
    public void PlaysAVideoOnlyWhenAskedAndThenPausesAndContinuesIt()
    {
        using MediaGallery gallery = Create(Video());
        player.Verify(x => x.Play(It.IsAny<string>()), Times.Never);
        Assert.Equal("Play", gallery.PlayText);

        gallery.PlayPauseCommand.Execute(null);

        Assert.True(gallery.IsPlaying);
        Assert.Equal("Pause", gallery.PlayText);

        gallery.PlayPauseCommand.Execute(null);

        Assert.False(gallery.IsPlaying);
        Assert.True(playback.Object.IsPaused);

        gallery.PlayPauseCommand.Execute(null);

        Assert.True(gallery.IsPlaying);
        player.Verify(x => x.Play("video"), Times.Once);
    }

    [Fact]
    public void ChoosingAnotherStopsTheVideo()
    {
        using MediaGallery gallery = Create(Video(), Screenshot("a"));
        gallery.PlayPauseCommand.Execute(null);

        gallery.NextCommand.Execute(null);

        playback.Verify(x => x.Dispose(), Times.Once);
        Assert.False(gallery.IsPlaying);
    }

    [Fact]
    public void ShowsAndChangesTheTimeOfThePlayingVideo()
    {
        playback.Setup(x => x.Position).Returns(TimeSpan.FromSeconds(65));
        playback.Setup(x => x.Duration).Returns(TimeSpan.FromSeconds(125));
        using MediaGallery gallery = Create(Video());
        gallery.PlayPauseCommand.Execute(null);
        Assert.False(gallery.CanSeek);
        Assert.Equal(1, gallery.SeekRange);

        gallery.Update();

        Assert.True(gallery.CanSeek);
        Assert.Equal(125, gallery.SeekRange);
        Assert.Equal(65, gallery.Position);
        Assert.Equal(125, gallery.Duration);
        Assert.Equal("1:05 / 2:05", gallery.TimeText);

        // What the slider writes back must not seek.
        gallery.Position = 65;
        playback.Verify(x => x.Seek(It.IsAny<TimeSpan>()), Times.Never);

        gallery.Position = 20;

        playback.Verify(x => x.Seek(TimeSpan.FromSeconds(20)));
        Assert.Equal("0:20 / 2:05", gallery.TimeText);
    }

    [Fact]
    public void PlaysAnEndedVideoAgainFromTheStart()
    {
        using MediaGallery gallery = Create(Video());
        gallery.PlayPauseCommand.Execute(null);
        playback.Setup(x => x.IsEnded).Returns(true);
        gallery.Update();
        Assert.Equal("Play", gallery.PlayText);

        gallery.PlayPauseCommand.Execute(null);

        playback.Verify(x => x.Seek(TimeSpan.Zero));
        player.Verify(x => x.Play("video"), Times.Once);
    }

    [Fact]
    public void KeepsTheVolumeAndSilenceForTheNextVideo()
    {
        using MediaGallery gallery = Create(Video(), Screenshot("a"));

        gallery.Volume = 0.4;
        gallery.ToggleMuteCommand.Execute(null);
        gallery.PlayPauseCommand.Execute(null);

        playback.VerifySet(x => x.Volume = 0);
        Assert.Equal("Unmute", gallery.MuteText);
        Assert.Equal(0, gallery.Volume);

        gallery.ToggleMuteCommand.Execute(null);

        playback.VerifySet(x => x.Volume = 0.4);
        Assert.Equal("Mute", gallery.MuteText);
        Assert.Equal(0.4, player.Object.Volume);
    }

    [Fact]
    public void SaysWhenVideosCannotBePlayed()
    {
        player.Setup(x => x.Play("video")).Throws(new VideoException("Install it."));
        using MediaGallery gallery = Create(Video(), Screenshot("a"));

        gallery.PlayPauseCommand.Execute(null);

        Assert.Equal("Install it.", gallery.Message);
        Assert.False(gallery.IsPlaying);

        gallery.NextCommand.Execute(null);

        Assert.Null(gallery.Message);
    }

    [Fact]
    public void StopsAVideoThatFailsAndSaysWhy()
    {
        using MediaGallery gallery = Create(Video());
        gallery.PlayPauseCommand.Execute(null);
        playback.Setup(x => x.Error).Returns("Broken.");

        gallery.Update();

        Assert.Equal("Broken.", gallery.Message);
        Assert.False(gallery.IsPlaying);
        playback.Verify(x => x.Dispose(), Times.Once);
    }

    [Fact]
    public void PlaysNothingOnceDisposed()
    {
        MediaGallery gallery = Create(Video());
        gallery.PlayPauseCommand.Execute(null);

        gallery.Dispose();
        gallery.Dispose();
        gallery.PlayPauseCommand.Execute(null);

        playback.Verify(x => x.Dispose(), Times.Once);
        player.Verify(x => x.Play("video"), Times.Once);
    }

    private MediaGallery Create(params StoreMedia[] media)
        => new(media, images.Object, player.Object);

    private StoreMedia Video()
        => new() { ThumbnailUrl = "poster-small", ImageUrl = "poster", VideoUrl = "video", Name = "Launch" };

    private StoreMedia Screenshot(string url)
        => new() { ThumbnailUrl = url + "-small", ImageUrl = url };
}
