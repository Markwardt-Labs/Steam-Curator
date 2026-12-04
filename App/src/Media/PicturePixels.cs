namespace Markwardt.SteamCurator;

/// <summary>A decoded picture's pixels.</summary>
internal sealed record PicturePixels
{
    /// <summary>Gets the width in pixels.</summary>
    public required int Width { get; init; }

    /// <summary>Gets the height in pixels.</summary>
    public required int Height { get; init; }

    /// <summary>Gets the pixels, row after row without gaps, four bytes each in the order red, green, blue, alpha.</summary>
    public required ReadOnlyMemory<byte> Pixels { get; init; }
}
