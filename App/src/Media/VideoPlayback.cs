namespace Markwardt.SteamCurator;

/// <summary>
/// One playing video. It reports nothing by itself: whoever shows it calls <see cref="Update"/> and
/// <see cref="TakeFrame"/> repeatedly, all from one thread.
/// </summary>
internal interface IVideoPlayback : IDisposable
{
    /// <summary>Gets or sets whether the user has paused the video.</summary>
    bool IsPaused { get; set; }

    /// <summary>Gets whether playing is waiting for more of the video to arrive.</summary>
    bool IsBuffering { get; }

    /// <summary>Gets whether the video has played to its end.</summary>
    bool IsEnded { get; }

    /// <summary>Gets how far the video has played.</summary>
    TimeSpan Position { get; }

    /// <summary>Gets the length of the video, or zero while it is not known.</summary>
    TimeSpan Duration { get; }

    /// <summary>Gets why the video stopped working, with a message fit to show the user, or null.</summary>
    string? Error { get; }

    /// <summary>Sets the volume, from 0 to 1.</summary>
    double Volume { set; }

    /// <summary>Takes in what has happened to the video since the last call.</summary>
    void Update();

    /// <summary>Gets the newest picture, if there is one that has not been taken.</summary>
    /// <returns>The picture, whose pixels are only valid until the next call, or null.</returns>
    VideoFrame? TakeFrame();

    /// <summary>Continues from another place in the video.</summary>
    /// <param name="position">The place.</param>
    void Seek(TimeSpan position);
}

/// <inheritdoc />
internal sealed class VideoPlayback : IVideoPlayback
{
    // The picture is no larger than it is shown, and square pixels let it be shown as it is.
    private readonly string videoSink = "videoconvert ! videoscale ! video/x-raw,format=BGRA,pixel-aspect-ratio=1/1,width=[1,1280],height=[1,720] ! appsink name=frames max-buffers=1 drop=true";
    private readonly string advice;
    private IntPtr player;
    private IntPtr frames;
    private IntPtr bus;
    private IntPtr prerolled;
    private byte[] pixels = [];
    private bool isPaused;

    /// <summary>Initializes a new instance of the <see cref="VideoPlayback"/> class, which starts playing.</summary>
    /// <param name="url">The address of the video.</param>
    /// <param name="element">The name of GStreamer's player element.</param>
    /// <param name="advice">What to tell the user to do about a video that cannot be played.</param>
    /// <exception cref="VideoException">GStreamer lacks what playing needs.</exception>
    public VideoPlayback(string url, string element, string advice)
    {
        this.advice = advice;
        player = GStreamer.MakeElement(element, null);
        IntPtr sink = GStreamer.ParseBin(videoSink, true, out IntPtr error);
        if (player == IntPtr.Zero || sink == IntPtr.Zero || error != IntPtr.Zero)
        {
            string reason = GStreamer.TakeError(error);
            Dispose();
            throw new VideoException($"GStreamer lacks a plugin that playing videos needs. {reason} {advice}");
        }

        frames = GStreamer.GetByName(sink, "frames");
        GStreamer.SetObject(player, "video-sink", sink);
        GStreamer.SetArgument(player, "uri", url);
        bus = GStreamer.GetBus(player);
        GStreamer.SetState(player, GStreamer.State.Playing);
    }

    /// <inheritdoc />
    public bool IsPaused
    {
        get => isPaused;
        set
        {
            isPaused = value;
            Apply();
        }
    }

    /// <inheritdoc />
    public bool IsBuffering { get; private set; }

    /// <inheritdoc />
    public bool IsEnded { get; private set; }

    /// <inheritdoc />
    public TimeSpan Position => player != IntPtr.Zero && GStreamer.QueryPosition(player, GStreamer.TimeFormat, out long time) ? FromNanoseconds(time) : TimeSpan.Zero;

    /// <inheritdoc />
    public TimeSpan Duration => player != IntPtr.Zero && GStreamer.QueryDuration(player, GStreamer.TimeFormat, out long time) ? FromNanoseconds(time) : TimeSpan.Zero;

    /// <inheritdoc />
    public string? Error { get; private set; }

    /// <inheritdoc />
    public double Volume
    {
        set
        {
            if (player != IntPtr.Zero)
            {
                GStreamer.SetArgument(player, "volume", value.ToString(CultureInfo.InvariantCulture));
            }
        }
    }

    /// <inheritdoc />
    public void Update()
    {
        while (bus != IntPtr.Zero && GStreamer.PopMessage(bus, GStreamer.WatchedMessages) is var message && message != IntPtr.Zero)
        {
            // The kind is told by the message's structure, of which the end of the stream has none.
            IntPtr structure = GStreamer.GetStructure(message);
            string? kind = structure == IntPtr.Zero ? null : Marshal.PtrToStringUTF8(GStreamer.GetStructureName(structure));
            if (kind is null)
            {
                IsEnded = true;
            }
            else if (kind == "GstMessageBuffering")
            {
                GStreamer.ParseBuffering(message, out int percent);
                IsBuffering = percent < 100;
                Apply();
            }
            else if (kind == "GstMessageError")
            {
                GStreamer.ParseError(message, out IntPtr error, out IntPtr debug);
                GStreamer.Free(debug);
                Error ??= $"This video could not be played. {GStreamer.TakeError(error).TrimEnd('.')}. If the connection is fine, a plugin may be missing. {advice}";
            }

            GStreamer.UnrefMiniObject(message);
        }
    }

    /// <inheritdoc />
    public VideoFrame? TakeFrame()
    {
        if (frames == IntPtr.Zero)
        {
            return null;
        }

        // A paused video has no new samples, only the one it is stopped on, which changes by seeking. That one is
        // asked for first, because pulling a sample discards it.
        if ((IsPaused || IsBuffering) && Take(GStreamer.PullPreroll(frames, 0), true) is VideoFrame stopped)
        {
            return stopped;
        }

        return Take(GStreamer.PullSample(frames, 0), false);
    }

    /// <inheritdoc />
    public void Seek(TimeSpan position)
    {
        if (player != IntPtr.Zero)
        {
            IsEnded = false;
            prerolled = IntPtr.Zero;
            GStreamer.Seek(player, GStreamer.TimeFormat, GStreamer.FlushToKeyFrame, position.Ticks * 100);
        }
    }

    /// <inheritdoc />
    public void Dispose()
    {
        if (player != IntPtr.Zero)
        {
            GStreamer.SetState(player, GStreamer.State.Null);
        }

        Release(ref frames);
        Release(ref bus);
        Release(ref player);
    }

    private void Apply()
    {
        if (player != IntPtr.Zero)
        {
            GStreamer.SetState(player, IsPaused || IsBuffering ? GStreamer.State.Paused : GStreamer.State.Playing);
        }
    }

    private VideoFrame? Take(IntPtr sample, bool isPreroll)
    {
        if (sample == IntPtr.Zero)
        {
            return null;
        }

        try
        {
            IntPtr buffer = GStreamer.GetBuffer(sample);
            if (isPreroll && buffer == prerolled)
            {
                return null;
            }

            prerolled = isPreroll ? buffer : IntPtr.Zero;
            return Read(sample, buffer);
        }
        finally
        {
            GStreamer.UnrefMiniObject(sample);
        }
    }

    private VideoFrame? Read(IntPtr sample, IntPtr buffer)
    {
        IntPtr structure = GStreamer.GetCapsStructure(GStreamer.GetCaps(sample), 0);
        if (!GStreamer.GetNumber(structure, "width", out int width) || !GStreamer.GetNumber(structure, "height", out int height)
            || !GStreamer.Map(buffer, out GStreamer.MapInfo map, GStreamer.ReadAccess))
        {
            return null;
        }

        try
        {
            int length = width * height * 4;
            if ((int)map.Size < length)
            {
                return null;
            }

            if (pixels.Length != length)
            {
                pixels = new byte[length];
            }

            Marshal.Copy(map.Data, pixels, 0, length);
            return new() { Width = width, Height = height, Pixels = pixels };
        }
        finally
        {
            GStreamer.Unmap(buffer, ref map);
        }
    }

    private TimeSpan FromNanoseconds(long time)
        => TimeSpan.FromTicks(Math.Max(0, time) / 100);

    private void Release(ref IntPtr handle)
    {
        if (handle != IntPtr.Zero)
        {
            GStreamer.Unref(handle);
            handle = IntPtr.Zero;
        }
    }
}
