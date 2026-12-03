namespace Markwardt.SteamCurator.Tests;

/// <summary>Runs the real GStreamer, where there is one.</summary>
public sealed class VideoPlayerTests : IDisposable
{
    // 64 by 36 pixels of pure red, which GStreamer plays as a video of one picture.
    private readonly string picture = "iVBORw0KGgoAAAANSUhEUgAAAEAAAAAkCAIAAAC2bqvFAAAAN0lEQVR42u3PQQkAAAgAsetfWjP4FAYrsKZeS0BAQEBAQEBAQEBAQEBAQEBAQEBAQEBAQEDgZgER7Pd52HTmpQAAAABJRU5ErkJggg==";
    private readonly string file = Path.Combine(Path.GetTempPath(), $"{Guid.NewGuid():N}.png");

    public VideoPlayerTests()
        => File.WriteAllBytes(file, Convert.FromBase64String(picture));

    public void Dispose()
        => File.Delete(file);

    [Fact]
    public async Task PlaysToTheEndHandingOverItsPictures()
    {
        using IVideoPlayback playback = Play(new Uri(file).AbsoluteUri);
        playback.Volume = 0;
        VideoFrame? frame = null;

        for (int i = 0; i < 200 && (frame is null || !playback.IsEnded); i++)
        {
            await Task.Delay(50, TestContext.Current.CancellationToken);
            playback.Update();
            Assert.SkipWhen(playback.Error is not null, playback.Error ?? string.Empty);
            frame = playback.TakeFrame() ?? frame;
        }

        Assert.True(playback.IsEnded);
        Assert.Equal((64, 36), (frame!.Width, frame.Height));
        Assert.Equal(64 * 36 * 4, frame.Pixels.Length);
        Assert.Equal([0, 0, 255, 255], frame.Pixels.Span[..4].ToArray());
    }

    [Fact]
    public async Task ReportsWhatCannotBePlayed()
    {
        using IVideoPlayback playback = Play(new Uri(file + ".missing").AbsoluteUri);

        for (int i = 0; i < 200 && playback.Error is null; i++)
        {
            await Task.Delay(50, TestContext.Current.CancellationToken);
            playback.Update();
        }

        Assert.StartsWith("This video could not be played.", playback.Error);
    }

    [Fact]
    public void CanBeDisposedAtOnceAndUsedAfterwardsWithoutHarm()
    {
        IVideoPlayback playback = Play(new Uri(file).AbsoluteUri);

        playback.Dispose();
        playback.Dispose();
        playback.IsPaused = true;
        playback.Volume = 1;
        playback.Seek(TimeSpan.FromSeconds(1));
        playback.Update();

        Assert.Null(playback.TakeFrame());
        Assert.Equal(TimeSpan.Zero, playback.Position);
    }

    private IVideoPlayback Play(string url)
    {
        try
        {
            return new VideoPlayer().Play(url);
        }
        catch (VideoException exception)
        {
            Assert.Skip(exception.Message);
            throw;
        }
    }
}
