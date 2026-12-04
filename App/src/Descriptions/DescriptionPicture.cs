namespace Markwardt.SteamCurator;

/// <summary>
/// One picture or clip of a description, as shown. A clip plays only while it is in view, and reports nothing by
/// itself: whoever shows it calls <see cref="Update"/> repeatedly.
/// </summary>
internal interface IDescriptionPicture : INotifyPropertyChanged, IDisposable
{
    /// <summary>Gets what the description says of it.</summary>
    DescriptionMedia Media { get; }

    /// <summary>Gets what to show now, once there is anything.</summary>
    Bitmap? Picture { get; }

    /// <summary>Gets whether it turned out that there is nothing to show.</summary>
    bool IsMissing { get; }

    /// <summary>Gets or sets whether it is on the screen.</summary>
    bool IsInView { get; set; }

    /// <summary>Downloads the picture.</summary>
    /// <param name="cancellation">Abandons the download.</param>
    /// <returns>A task that completes when the picture is shown, if it can be.</returns>
    Task Load(CancellationToken cancellation = default);

    /// <summary>Shows what a playing clip has come to since the last call.</summary>
    void Update();
}

/// <inheritdoc cref="IDescriptionPicture" />
/// <param name="media">What the description says of it.</param>
/// <param name="images">Downloads the picture.</param>
/// <param name="videos">Plays the clip.</param>
internal sealed partial class DescriptionPicture(DescriptionMedia media, IImageLoader images, IVideoPlayer videos) : ObservableObject, IDescriptionPicture
{
    private readonly VideoSurface surface = new();
    private IVideoPlayback? playback;
    private Bitmap? still;
    private bool isUnplayable;
    private bool isLoaded;
    private bool isDisposed;

    /// <inheritdoc />
    public DescriptionMedia Media => media;

    /// <inheritdoc />
    [ObservableProperty]
    public partial Bitmap? Picture { get; private set; }

    /// <inheritdoc />
    [ObservableProperty]
    public partial bool IsMissing { get; private set; }

    /// <inheritdoc />
    public bool IsInView
    {
        get;
        set
        {
            if (value == field || isDisposed)
            {
                return;
            }

            field = value;
            if (value)
            {
                Play();
            }
            else
            {
                Stop();
            }
        }
    }

    /// <inheritdoc />
    public async Task Load(CancellationToken cancellation = default)
    {
        Bitmap? picture = media.ImageUrl is string url ? await images.Load(url, cancellation) : null;
        if (isDisposed || cancellation.IsCancellationRequested)
        {
            picture?.Dispose();
            return;
        }

        still = picture;
        isLoaded = true;

        // A clip that has started meanwhile keeps its place.
        if (surface.Current is null)
        {
            Picture = picture;
        }

        Report();
    }

    /// <inheritdoc />
    public void Update()
    {
        if (playback is not IVideoPlayback current)
        {
            return;
        }

        current.Update();
        if (current.Error is not null)
        {
            // The still picture is left, and the viewer above says what videos need.
            isUnplayable = true;
            Stop();
            Report();
            return;
        }

        if (current.TakeFrame() is VideoFrame frame)
        {
            Picture = surface.Draw(frame);
            Report();
        }

        if (current.IsEnded)
        {
            current.Seek(TimeSpan.Zero);
        }
    }

    /// <inheritdoc />
    public void Dispose()
    {
        if (isDisposed)
        {
            return;
        }

        Stop();
        isDisposed = true;

        // Taken off the screen before it is freed.
        Picture = null;
        still?.Dispose();
        still = null;
    }

    private void Play()
    {
        if (media.VideoUrl is not string url || isUnplayable || playback is not null)
        {
            return;
        }

        try
        {
            playback = videos.Play(url);
            playback.Volume = 0;
        }
        catch (VideoException)
        {
            isUnplayable = true;
            Report();
        }
    }

    private void Stop()
    {
        playback?.Dispose();
        playback = null;
        if (surface.Current is not null)
        {
            Picture = still;
            surface.Clear();
        }
    }

    // Nothing is missing while something may still arrive.
    private void Report()
        => IsMissing = isLoaded && Picture is null && (media.VideoUrl is null || isUnplayable);
}
