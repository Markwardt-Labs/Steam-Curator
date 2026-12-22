namespace Markwardt.SteamCurator;

/// <summary>How much each thing counts when games are ordered by their descriptors.</summary>
internal sealed record RankingWeights
{
    /// <summary>Gets the power a descriptor's share among the seeds is raised to, which favors what several of them share.</summary>
    public double SharedPower { get; init; } = 2;

    /// <summary>Gets how much of the match is likeness to the closest seeds, the rest being how much of what the seeds share is had.</summary>
    public double NearestShare { get; init; } = 0.25;

    /// <summary>Gets how many of the closest seeds a game is compared with.</summary>
    public int NearestCount { get; init; } = 2;

    /// <summary>Gets the most a descriptor's rarity makes it count.</summary>
    public double RarityLimit { get; init; } = 4;

    /// <summary>Gets the power the match is raised to, which sets how much it counts against a game's reviews.</summary>
    public double MatchPower { get; init; } = 2;

    /// <summary>Gets how much what the order was without descriptors still counts.</summary>
    public double MeritShare { get; init; } = 0.3;

    /// <summary>Gets how strongly what the user's notes like and dislike raises and lowers the games that have it.</summary>
    public double NoteWeight { get; init; } = 1.5;

    /// <summary>Gets how much more a descriptor the notes speak of counts when games are compared.</summary>
    public double NoteEmphasis { get; init; } = 2;

    /// <summary>Gets how much being like the seeds by store tags counts.</summary>
    public double TagPower { get; init; } = 3;

    /// <summary>Gets how much the least alike by store tags keeps, before the power.</summary>
    public double TagFloor { get; init; } = 0.3;

    /// <summary>Gets how much being like the games the user appraised highly counts.</summary>
    public double TasteWeight { get; init; } = 0.2;
}
