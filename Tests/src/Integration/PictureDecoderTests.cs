namespace Markwardt.SteamCurator.Tests;

public sealed class PictureDecoderTests
{
    private readonly PictureDecoder decoder = new();

    [Fact]
    public void ReadsAvifAtItsOwnSizeOrAWantedWidth()
    {
        // Half transparent red, in 8 bits each.
        using NetVips.Image black = NetVips.Image.Black(16, 8, bands: 4);
        using NetVips.Image red = (black + new double[] { 255, 0, 0, 128 }).Cast(NetVips.Enums.BandFormat.Uchar);
        using NetVips.Image picture = red.Copy(interpretation: NetVips.Enums.Interpretation.Srgb);
        byte[] avif = picture.HeifsaveBuffer(compression: NetVips.Enums.ForeignHeifCompression.Av1, lossless: true);

        PicturePixels whole = decoder.ReadAvif(avif)!;
        PicturePixels small = decoder.ReadAvif(avif, 8)!;

        Assert.Equal((16, 8, 16 * 8 * 4), (whole.Width, whole.Height, whole.Pixels.Length));
        Assert.Equal((8, 4, 8 * 4 * 4), (small.Width, small.Height, small.Pixels.Length));
        Assert.Equal([255, 0, 0, 128], whole.Pixels[..4].ToArray().Select(x => (int)x));
    }

    [Fact]
    public void LeavesOtherFormatsToTheToolkit()
    {
        Assert.Null(decoder.ReadAvif("not a picture at all"u8.ToArray()));
        Assert.Null(decoder.ReadAvif(new byte[] { 1, 2 }));
    }
}
