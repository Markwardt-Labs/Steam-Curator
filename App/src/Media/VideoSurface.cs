namespace Markwardt.SteamCurator;

/// <summary>The bitmaps a playing video is drawn to.</summary>
internal interface IVideoSurface
{
    /// <summary>Gets the bitmap last drawn to, or null before the first picture.</summary>
    Bitmap? Current { get; }

    /// <summary>Draws a picture of the video.</summary>
    /// <param name="frame">The picture.</param>
    /// <returns>The bitmap now holding it, which differs from the one before so that showing it draws again.</returns>
    Bitmap Draw(VideoFrame frame);

    /// <summary>Frees the bitmaps, which must no longer be shown.</summary>
    void Clear();
}

/// <inheritdoc />
internal sealed class VideoSurface : IVideoSurface
{
    // Drawn to in turn, because only giving a viewer a different picture makes it draw again.
    private WriteableBitmap? front;
    private WriteableBitmap? back;

    /// <inheritdoc />
    public Bitmap? Current => front;

    /// <inheritdoc />
    public Bitmap Draw(VideoFrame frame)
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
        return target;
    }

    /// <inheritdoc />
    public void Clear()
    {
        front?.Dispose();
        back?.Dispose();
        front = null;
        back = null;
    }
}
