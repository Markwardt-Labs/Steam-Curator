namespace Markwardt.SteamCurator;

/// <summary>How strongly the user's games lean toward liking or disliking a tag.</summary>
internal sealed record TagLean
{
    /// <summary>Gets the tag's id.</summary>
    public required int TagId { get; init; }

    /// <summary>Gets how far the games with the tag are thought of above, if positive, or below, if negative, the average.</summary>
    public required double Weight { get; init; }

    /// <summary>Gets whether the user chose the tag's lean, rather than their games saying it.</summary>
    public bool IsPinned { get; init; }
}
