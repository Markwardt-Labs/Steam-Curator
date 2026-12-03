namespace Markwardt.SteamCurator;

/// <summary>A game's screenshots and videos, one of which is shown at a time.</summary>
internal interface IMediaGallery : INotifyPropertyChanged, IDisposable
{
    /// <summary>Gets the screenshots and videos, in the order they are cycled through.</summary>
    IReadOnlyList<IMediaItem> Items { get; }

    /// <summary>Gets or sets the one shown. Choosing another stops a playing video.</summary>
    IMediaItem? Selected { get; set; }

    /// <summary>Gets what the viewer shows: a screenshot, or a video's poster or playing picture.</summary>
    Bitmap? Picture { get; }

    /// <summary>Gets which one is shown out of how many, with a video's title.</summary>
    string Caption { get; }

    /// <summary>Gets whether a video is shown.</summary>
    bool IsVideo { get; }

    /// <summary>Gets whether the video is playing.</summary>
    bool IsPlaying { get; }

    /// <summary>Gets whether the video is waiting for more of itself to arrive.</summary>
    bool IsBuffering { get; }

    /// <summary>Gets what the play button would do.</summary>
    string PlayText { get; }

    /// <summary>Gets or sets how many seconds of the video have played. Setting it seeks.</summary>
    double Position { get; set; }

    /// <summary>Gets the length of the video in seconds, or zero while it is not known.</summary>
    double Duration { get; }

    /// <summary>Gets whether the video's length is known, without which there is nowhere to move to.</summary>
    bool CanSeek { get; }

    /// <summary>Gets the far end of the bar that shows the position: the length, once known.</summary>
    double SeekRange { get; }

    /// <summary>Gets the position and length as text.</summary>
    string TimeText { get; }

    /// <summary>Gets or sets the volume, from 0 to 1.</summary>
    double Volume { get; set; }

    /// <summary>Gets what the mute button would do.</summary>
    string MuteText { get; }

    /// <summary>Gets why the video cannot be played, or null.</summary>
    string? Message { get; }

    /// <summary>Gets the latest loading of the shown picture, completed when none is under way.</summary>
    Task Loading { get; }

    /// <summary>Gets the command that shows the next one, going round from the last to the first.</summary>
    IRelayCommand NextCommand { get; }

    /// <summary>Gets the command that shows the one before, going round from the first to the last.</summary>
    IRelayCommand PreviousCommand { get; }

    /// <summary>Gets the command that starts, pauses or continues the video.</summary>
    IRelayCommand PlayPauseCommand { get; }

    /// <summary>Gets the command that silences videos or lets them be heard again.</summary>
    IRelayCommand ToggleMuteCommand { get; }

    /// <summary>Downloads the thumbnails.</summary>
    /// <param name="cancellation">Abandons the downloads.</param>
    /// <returns>A task that completes when all that can be had are shown.</returns>
    Task LoadThumbnails(CancellationToken cancellation = default);

    /// <summary>Brings the viewer up to date with the playing video. Called many times a second.</summary>
    void Update();
}

/// <inheritdoc cref="IMediaGallery" />
internal sealed partial class MediaGallery : ObservableObject, IMediaGallery
{
    private readonly IImageLoader images;
    private readonly IVideoPlayer player;
    private readonly int pictureWidth = 1280;
    private readonly int thumbnailWidth = 160;

    // Fewer at once than the loader allows, so that the picture being looked at does not wait behind them all.
    private readonly int thumbnailBatch = 3;
    private readonly CancellationTokenSource lifetime = new();
    private CancellationTokenSource showing = new();
    private IVideoPlayback? playback;
    private Bitmap? still;

    // Drawn to in turn, because only giving the viewer a different picture makes it draw again.
    private WriteableBitmap? front;
    private WriteableBitmap? back;
    private double position;
    private bool isDisposed;

    /// <summary>Initializes a new instance of the <see cref="MediaGallery"/> class, showing the first one.</summary>
    /// <param name="media">The screenshots and videos.</param>
    /// <param name="images">Downloads the pictures.</param>
    /// <param name="player">Plays the videos.</param>
    public MediaGallery(IReadOnlyList<StoreMedia> media, IImageLoader images, IVideoPlayer player)
    {
        this.images = images;
        this.player = player;
        int screenshot = 0;
        Items = media.Select(x => new MediaItem(x, x.VideoUrl is null ? $"Screenshot {++screenshot}" : x.Name ?? "Video")).ToList();
        NextCommand = new RelayCommand(() => Step(1), () => Items.Count > 1);
        PreviousCommand = new RelayCommand(() => Step(-1), () => Items.Count > 1);
        PlayPauseCommand = new RelayCommand(PlayPause);
        ToggleMuteCommand = new RelayCommand(ToggleMute);
        Selected = Items.Count > 0 ? Items[0] : null;
    }

    /// <inheritdoc />
    public IReadOnlyList<IMediaItem> Items { get; }

    /// <inheritdoc />
    public IMediaItem? Selected
    {
        get;
        set
        {
            // A list can report nothing as chosen while it is being taken off the screen.
            if (value is null || value == field || isDisposed)
            {
                return;
            }

            field = value;
            Show();
        }
    }

    /// <inheritdoc />
    [ObservableProperty]
    public partial Bitmap? Picture { get; private set; }

    /// <inheritdoc />
    public string Caption => Selected is not IMediaItem selected
        ? string.Empty
        : $"{IndexOf(selected) + 1} of {Items.Count}{(selected.IsVideo ? $"  -  {selected.Name}" : string.Empty)}";

    /// <inheritdoc />
    public bool IsVideo => Selected?.IsVideo == true;

    /// <inheritdoc />
    public bool IsPlaying => playback is { IsPaused: false, IsEnded: false };

    /// <inheritdoc />
    public bool IsBuffering => IsPlaying && playback!.IsBuffering;

    /// <inheritdoc />
    public string PlayText => IsPlaying ? "Pause" : "Play";

    /// <inheritdoc />
    public double Position
    {
        get => position;
        set
        {
            // The slider also writes back what it was just given, which must not seek.
            if (playback is null || Math.Abs(value - position) < 0.5)
            {
                return;
            }

            position = value;
            playback.Seek(TimeSpan.FromSeconds(value));
            OnPropertyChanged();
            OnPropertyChanged(nameof(TimeText));
        }
    }

    /// <inheritdoc />
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanSeek), nameof(SeekRange))]
    public partial double Duration { get; private set; }

    /// <inheritdoc />
    public bool CanSeek => Duration > 0;

    // A bar of no length would show its position at the far end.
    /// <inheritdoc />
    public double SeekRange => CanSeek ? Duration : 1;

    /// <inheritdoc />
    public string TimeText => Duration > 0 ? $"{Clock(Position)} / {Clock(Duration)}" : string.Empty;

    /// <inheritdoc />
    public double Volume
    {
        get => player.IsMuted ? 0 : player.Volume;
        set
        {
            if (Math.Abs(value - Volume) < 0.001)
            {
                return;
            }

            player.Volume = value;
            player.IsMuted = false;
            ApplyVolume();
        }
    }

    /// <inheritdoc />
    public string MuteText => player.IsMuted ? "Unmute" : "Mute";

    /// <inheritdoc />
    [ObservableProperty]
    public partial string? Message { get; private set; }

    /// <inheritdoc />
    public Task Loading { get; private set; } = Task.CompletedTask;

    /// <inheritdoc />
    public IRelayCommand NextCommand { get; }

    /// <inheritdoc />
    public IRelayCommand PreviousCommand { get; }

    /// <inheritdoc />
    public IRelayCommand PlayPauseCommand { get; }

    /// <inheritdoc />
    public IRelayCommand ToggleMuteCommand { get; }

    /// <inheritdoc />
    public async Task LoadThumbnails(CancellationToken cancellation = default)
    {
        using CancellationTokenSource either = CancellationTokenSource.CreateLinkedTokenSource(cancellation, lifetime.Token);
        try
        {
            foreach (IMediaItem[] batch in Items.Chunk(thumbnailBatch))
            {
                await Task.WhenAll(batch.Select(x => LoadThumbnail(x, either.Token)));
            }
        }
        catch (OperationCanceledException) when (either.IsCancellationRequested)
        {
        }
    }

    /// <inheritdoc />
    public void Update()
    {
        if (playback is not IVideoPlayback current)
        {
            return;
        }

        current.Update();
        if (current.Error is string error)
        {
            Stop();
            Picture = still ?? Selected?.Thumbnail;
            Message = error;
            return;
        }

        if (current.TakeFrame() is VideoFrame frame)
        {
            Draw(frame);
        }

        double duration = current.Duration.TotalSeconds;
        if (duration > 0)
        {
            Duration = duration;
        }

        // A stream that has ended no longer says where it is.
        position = current.IsEnded ? Duration : Math.Min(current.Position.TotalSeconds, Duration);
        OnPropertyChanged(nameof(Position));
        OnPropertyChanged(nameof(TimeText));
        ReportState();
    }

    /// <inheritdoc />
    public void Dispose()
    {
        if (isDisposed)
        {
            return;
        }

        isDisposed = true;
        lifetime.Cancel();
        showing.Cancel();
        Stop();

        // Taken off the screen before they are freed.
        Picture = null;
        still?.Dispose();
        still = null;
        foreach (IMediaItem item in Items)
        {
            Bitmap? thumbnail = item.Thumbnail;
            item.Thumbnail = null;
            thumbnail?.Dispose();
        }
    }

    private void Show()
    {
        showing.Cancel();
        showing = new();
        Stop();
        Bitmap? previous = still;
        still = null;
        Message = null;
        Picture = Selected?.Thumbnail;
        previous?.Dispose();
        OnPropertyChanged(nameof(Selected));
        OnPropertyChanged(nameof(Caption));
        OnPropertyChanged(nameof(IsVideo));
        Loading = LoadPicture(Selected!, showing.Token);
    }

    // The thumbnail stands in until the full picture has arrived.
    private async Task LoadPicture(IMediaItem item, CancellationToken cancellation = default)
    {
        try
        {
            Bitmap? picture = await images.LoadThumbnail(item.Media.ImageUrl, pictureWidth, cancellation);
            if (cancellation.IsCancellationRequested)
            {
                picture?.Dispose();
                return;
            }

            still = picture;

            // A video that has started meanwhile keeps the viewer.
            if (picture is not null && front is null)
            {
                Picture = picture;
            }
        }
        catch (OperationCanceledException) when (cancellation.IsCancellationRequested)
        {
        }
    }

    private async Task LoadThumbnail(IMediaItem item, CancellationToken cancellation = default)
    {
        Bitmap? thumbnail = await images.LoadThumbnail(item.Media.ThumbnailUrl, thumbnailWidth, cancellation);
        if (cancellation.IsCancellationRequested)
        {
            thumbnail?.Dispose();
            return;
        }

        item.Thumbnail = thumbnail;
        if (item == Selected && Picture is null)
        {
            Picture = thumbnail;
        }
    }

    private void Step(int by)
        => Selected = Items[(IndexOf(Selected!) + by + Items.Count) % Items.Count];

    private int IndexOf(IMediaItem item)
    {
        int index = 0;
        while (index < Items.Count && Items[index] != item)
        {
            index++;
        }

        return index;
    }

    private void PlayPause()
    {
        if (isDisposed || Selected?.Media.VideoUrl is not string url)
        {
            return;
        }

        if (playback is null)
        {
            Message = null;
            try
            {
                playback = player.Play(url);
                ApplyVolume();
            }
            catch (VideoException exception)
            {
                Message = exception.Message;
            }
        }
        else if (playback.IsEnded)
        {
            playback.Seek(TimeSpan.Zero);
            playback.IsPaused = false;
        }
        else
        {
            playback.IsPaused = !playback.IsPaused;
        }

        ReportState();
    }

    private void Stop()
    {
        playback?.Dispose();
        playback = null;
        position = 0;
        Duration = 0;
        WriteableBitmap? shown = front;
        WriteableBitmap? spare = back;
        front = null;
        back = null;
        if (shown is not null && Picture == shown)
        {
            Picture = null;
        }

        shown?.Dispose();
        spare?.Dispose();
        OnPropertyChanged(nameof(Position));
        OnPropertyChanged(nameof(TimeText));
        ReportState();
    }

    private void ReportState()
    {
        OnPropertyChanged(nameof(IsPlaying));
        OnPropertyChanged(nameof(IsBuffering));
        OnPropertyChanged(nameof(PlayText));
    }

    private void ToggleMute()
    {
        player.IsMuted = !player.IsMuted;
        ApplyVolume();
    }

    private void ApplyVolume()
    {
        if (playback is not null)
        {
            playback.Volume = Volume;
        }

        OnPropertyChanged(nameof(Volume));
        OnPropertyChanged(nameof(MuteText));
    }

    private void Draw(VideoFrame frame)
    {
        PixelSize size = new(frame.Width, frame.Height);
        WriteableBitmap? target = back;
        if (target is null || target.PixelSize != size)
        {
            target?.Dispose();
            target = new(size, new Vector(96, 96), PixelFormat.Bgra8888, AlphaFormat.Opaque);
        }

        if (!MemoryMarshal.TryGetArray(frame.Pixels, out ArraySegment<byte> pixels))
        {
            pixels = frame.Pixels.ToArray();
        }

        int row = frame.Width * 4;
        using (ILockedFramebuffer buffer = target.Lock())
        {
            for (int y = 0; y < frame.Height; y++)
            {
                Marshal.Copy(pixels.Array!, pixels.Offset + (y * row), buffer.Address + (y * buffer.RowBytes), row);
            }
        }

        back = front;
        front = target;
        Picture = target;
    }

    private string Clock(double seconds)
        => TimeSpan.FromSeconds(seconds).ToString(@"m\:ss", CultureInfo.InvariantCulture);
}
