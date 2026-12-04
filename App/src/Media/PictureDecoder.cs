namespace Markwardt.SteamCurator;

/// <summary>Turns downloaded picture files into bitmaps.</summary>
internal interface IPictureDecoder
{
    /// <summary>Decodes a picture.</summary>
    /// <param name="data">The file's contents.</param>
    /// <param name="width">The width to decode at, or null for the picture's own.</param>
    /// <returns>The picture.</returns>
    Bitmap Decode(ReadOnlyMemory<byte> data, int? width = null);

    /// <summary>Decodes a picture that the toolkit cannot read by itself, which is one in the AVIF format.</summary>
    /// <param name="data">The file's contents.</param>
    /// <param name="width">The width to decode at, or null for the picture's own.</param>
    /// <returns>The pixels, or null if the file is of another format.</returns>
    PicturePixels? ReadAvif(ReadOnlyMemory<byte> data, int? width = null);
}

/// <inheritdoc />
internal sealed class PictureDecoder : IPictureDecoder
{
    // The kinds of AVIF file, still and animated, which are named after the length of their first box.
    private readonly string[] avifKinds = ["ftypavif", "ftypavis"];

    /// <inheritdoc />
    public Bitmap Decode(ReadOnlyMemory<byte> data, int? width = null)
    {
        if (ReadAvif(data, width) is PicturePixels picture)
        {
            return ToBitmap(picture);
        }

        using MemoryStream stream = new(data.ToArray());
        return width is int wanted ? Bitmap.DecodeToWidth(stream, wanted) : new Bitmap(stream);
    }

    // Most pictures in store descriptions are AVIF, which libvips reads.
    /// <inheritdoc />
    public PicturePixels? ReadAvif(ReadOnlyMemory<byte> data, int? width = null)
    {
        if (data.Length < 12 || !avifKinds.Contains(Encoding.ASCII.GetString(data.Span[4..12])))
        {
            return null;
        }

        using NetVips.Image loaded = NetVips.Image.NewFromBuffer(data.ToArray());
        using NetVips.Image colored = loaded.Colourspace(NetVips.Enums.Interpretation.Srgb);
        using NetVips.Image opaque = colored.HasAlpha() ? colored.Copy() : colored.Bandjoin(255);
        using NetVips.Image sized = width is int wanted ? opaque.Resize((double)wanted / opaque.Width) : opaque.Copy();
        using NetVips.Image bytes = sized.Cast(NetVips.Enums.BandFormat.Uchar);
        return new() { Width = bytes.Width, Height = bytes.Height, Pixels = bytes.WriteToMemory<byte>() };
    }

    private Bitmap ToBitmap(PicturePixels picture)
    {
        GCHandle pinned = GCHandle.Alloc(picture.Pixels.ToArray(), GCHandleType.Pinned);
        try
        {
            return new Bitmap(
                PixelFormat.Rgba8888, AlphaFormat.Unpremul, pinned.AddrOfPinnedObject(), new PixelSize(picture.Width, picture.Height), new Vector(96, 96), picture.Width * 4);
        }
        finally
        {
            pinned.Free();
        }
    }
}
