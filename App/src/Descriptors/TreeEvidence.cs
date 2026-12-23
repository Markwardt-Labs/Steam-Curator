namespace Markwardt.SteamCurator;

/// <summary>What the AI is told of the user's games when it changes the tree.</summary>
internal sealed record TreeEvidence
{
    /// <summary>Gets the tags the user's games lean toward or away from, each with how many wanted and unwanted games have it.</summary>
    public IReadOnlyList<(string Tag, bool IsLiked, int Wanted, int Unwanted)> Trends { get; init; } = [];

    /// <summary>Gets the games the user has judged, dismissed or tracked.</summary>
    public IReadOnlyList<EvidenceGame> Games { get; init; } = [];

    /// <summary>
    /// Gets pairs of a wanted game and an unwanted one that the store tags much alike, so that what sets them apart is what
    /// tags cannot tell.
    /// </summary>
    public IReadOnlyList<(string Wanted, string Unwanted)> Contrasts { get; init; } = [];

    /// <summary>Gets how many of the described games have each descriptor of the tree.</summary>
    public IReadOnlyDictionary<int, DescriptorUsage> Usage { get; init; } = new Dictionary<int, DescriptorUsage>();

    /// <summary>Gets pairs of descriptors of the tree found on nearly the same games.</summary>
    public IReadOnlyList<(int First, int Second)> Overlaps { get; init; } = [];

    /// <summary>Gets what the user wrote of games, each with what they appraised the game, which says how much it matters.</summary>
    public IReadOnlyList<(string Name, Appraisal? Appraisal, string Liked, string Disliked)> Notes { get; init; } = [];

    /// <summary>Gets which descriptors of the tree the notes were understood to like and dislike, once for each game.</summary>
    public IReadOnlyList<NoteMark> Marks { get; init; } = [];

    /// <summary>Gets the descriptors of the tree that may not be changed.</summary>
    public IReadOnlyList<int> Locked { get; init; } = [];

    /// <summary>Gets how much the user set by hand that they like descriptors of the tree, from -100 to 100.</summary>
    public IReadOnlyDictionary<int, int> SetScores { get; init; } = new Dictionary<int, int>();
}
