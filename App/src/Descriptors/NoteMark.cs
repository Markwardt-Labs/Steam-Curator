namespace Markwardt.SteamCurator;

/// <summary>Something a note says the user likes or dislikes.</summary>
internal sealed record NoteMark
{
    /// <summary>Gets the descriptor.</summary>
    public required int DescriptorId { get; init; }

    /// <summary>Gets whether the user likes it.</summary>
    public required bool IsLiked { get; init; }
}
