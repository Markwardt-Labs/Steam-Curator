namespace Markwardt.SteamCurator;

/// <summary>Plays videos.</summary>
internal interface IVideoPlayer
{
    /// <summary>Gets or sets the volume the user chose, from 0 to 1, for the next video to start with.</summary>
    double Volume { get; set; }

    /// <summary>Gets or sets whether the user silenced videos, for the next video to start with.</summary>
    bool IsMuted { get; set; }

    /// <summary>Starts playing a video.</summary>
    /// <param name="url">The address of the video or of its stream's playlist.</param>
    /// <returns>The playing video, to be disposed when no longer wanted.</returns>
    /// <exception cref="VideoException">Videos cannot be played on this machine.</exception>
    IVideoPlayback Play(string url);
}

/// <summary>Plays videos with the system's GStreamer, which is not shipped with the application.</summary>
internal sealed class VideoPlayer : IVideoPlayer
{
    private bool isInitialized;
    private Version version = new();

    /// <inheritdoc />
    public double Volume { get; set; } = 1;

    /// <inheritdoc />
    public bool IsMuted { get; set; }

    private string Advice => OperatingSystem.IsWindows()
        ? "Install the 64-bit MSVC runtime of GStreamer from gstreamer.freedesktop.org, choosing a complete installation."
        : "Install GStreamer's good and libav plugins, which on Ubuntu are gstreamer1.0-plugins-good and gstreamer1.0-libav.";

    /// <inheritdoc />
    public IVideoPlayback Play(string url)
    {
        try
        {
            Initialize();

            // Before 1.22 only the older player can use the streaming plugins of its time.
            return new VideoPlayback(url, version >= new Version(1, 22) ? "playbin3" : "playbin", Advice);
        }
        catch (Exception exception) when (exception is DllNotFoundException or EntryPointNotFoundException or BadImageFormatException)
        {
            throw new VideoException($"Videos need GStreamer, which was not found. {Advice}", exception);
        }
    }

    private void Initialize()
    {
        if (isInitialized)
        {
            return;
        }

        // Its guard around loading plugins takes over a signal that .NET needs.
        GStreamer.SetSegmentationTrap(false);
        if (!GStreamer.InitCheck(IntPtr.Zero, IntPtr.Zero, out IntPtr error))
        {
            throw new VideoException($"GStreamer could not start: {GStreamer.TakeError(error)} {Advice}");
        }

        GStreamer.GetVersion(out uint major, out uint minor, out uint micro, out _);
        version = new((int)major, (int)minor, (int)micro);
        isInitialized = true;
    }
}
