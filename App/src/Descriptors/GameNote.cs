namespace Markwardt.SteamCurator;

/// <summary>What the user wrote of a game, and what the AI made of it.</summary>
internal sealed record GameNote
{
    /// <summary>Gets the game.</summary>
    public required uint AppId { get; init; }

    /// <summary>Gets what the user liked.</summary>
    public string Liked { get; init; } = string.Empty;

    /// <summary>Gets what the user disliked.</summary>
    public string Disliked { get; init; } = string.Empty;

    /// <summary>Gets what the note was understood to say.</summary>
    public IReadOnlyList<NoteMark> Marks { get; init; } = [];

    /// <summary>Gets whether the AI has read the note as it now is.</summary>
    public bool IsRead { get; init; }

    /// <summary>Gets whether there is nothing in it.</summary>
    [JsonIgnore]
    public bool IsEmpty => string.IsNullOrWhiteSpace(Liked) && string.IsNullOrWhiteSpace(Disliked);

    /// <summary>Gets whether nothing is missing from it.</summary>
    [JsonIgnore]
    public bool IsWhole => Liked is not null && Disliked is not null && Marks is not null;
}
