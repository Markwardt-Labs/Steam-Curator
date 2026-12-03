namespace Markwardt.SteamCurator;

/// <summary>A screenshot or video that a game's store page shows.</summary>
internal sealed record StoreMedia
{
    /// <summary>Gets the address of a small picture standing for it.</summary>
    public required string ThumbnailUrl { get; init; }

    /// <summary>Gets the address of the full screenshot, or of the picture a video shows before it plays.</summary>
    public required string ImageUrl { get; init; }

    /// <summary>Gets the address of a video's stream, or null for a screenshot.</summary>
    public string? VideoUrl { get; init; }

    /// <summary>Gets a video's title, or null for a screenshot.</summary>
    public string? Name { get; init; }
}
