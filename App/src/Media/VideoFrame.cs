namespace Markwardt.SteamCurator;

/// <summary>One picture of a playing video.</summary>
internal sealed record VideoFrame
{
    /// <summary>Gets the width in pixels.</summary>
    public required int Width { get; init; }

    /// <summary>Gets the height in pixels.</summary>
    public required int Height { get; init; }

    /// <summary>Gets the pixels, row after row without gaps, four bytes each in the order blue, green, red, alpha.</summary>
    public required ReadOnlyMemory<byte> Pixels { get; init; }
}
