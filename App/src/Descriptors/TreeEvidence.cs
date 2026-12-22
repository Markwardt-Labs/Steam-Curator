namespace Markwardt.SteamCurator;

/// <summary>What the AI is told of the user's games when it changes the tree.</summary>
internal sealed record TreeEvidence
{
    /// <summary>Gets the tags the user's games lean toward or away from, each with how many wanted and unwanted games have it.</summary>
    public IReadOnlyList<(string Tag, bool IsLiked, int Wanted, int Unwanted)> Trends { get; init; } = [];

    /// <summary>Gets the games the user has judged, dismissed or tracked: the name of each with what the user said of it.</summary>
    public IReadOnlyList<(string Name, string Verdict, string Summary)> Games { get; init; } = [];

    /// <summary>Gets what the user wrote of games, each with what they appraised the game, which says how much it matters.</summary>
    public IReadOnlyList<(string Name, Appraisal? Appraisal, string Liked, string Disliked)> Notes { get; init; } = [];

    /// <summary>Gets which descriptors of the tree the notes were understood to like and dislike, once for each game.</summary>
    public IReadOnlyList<NoteMark> Marks { get; init; } = [];

    /// <summary>Gets the descriptors of the tree that may not be changed.</summary>
    public IReadOnlyList<int> Locked { get; init; } = [];

    /// <summary>Gets how much the user set by hand that they like descriptors of the tree, from -100 to 100.</summary>
    public IReadOnlyDictionary<int, int> SetScores { get; init; } = new Dictionary<int, int>();
}
