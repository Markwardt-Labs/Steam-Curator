namespace Markwardt.SteamCurator;

/// <summary>How much each thing counts when games are ordered by their descriptors.</summary>
internal sealed record RankingWeights
{
    /// <summary>Gets the power a descriptor's share among the seeds is raised to, which favors what most of them share.</summary>
    public double SharedPower { get; init; } = 3;

    /// <summary>Gets how much of the match is likeness to the closest seeds, the rest being how much of what the seeds share is had.</summary>
    public double NearestShare { get; init; } = 0.25;

    /// <summary>Gets how many of the closest seeds a game is compared with.</summary>
    public int NearestCount { get; init; } = 2;

    /// <summary>Gets the power the match is raised to, which sets how much it counts against a game's reviews.</summary>
    public double MatchPower { get; init; } = 2;

    /// <summary>
    /// Gets the power how a game stood before description is raised to, which keeps what the store says for it: how many of a
    /// group's games it is listed with, its tags and its reviews.
    /// </summary>
    public double PriorPower { get; init; } = 0.5;

    /// <summary>Gets what is added to that standing first, so that the lowest keeps some of its score.</summary>
    public double PriorFloor { get; init; } = 0.05;

    /// <summary>Gets how much what the order was without descriptors still counts.</summary>
    public double MeritShare { get; init; } = 0.3;

    /// <summary>Gets how much of its score being like the seeds by store tags moves, from the least alike to the most.</summary>
    public double TagShare { get; init; } = 0.2;

    /// <summary>Gets the strength from which what every seed has is close to required.</summary>
    public double EssentialStrength { get; init; } = 0.7;

    /// <summary>Gets the share of the seeds that must have a descriptor for it to be required, which for a few is all of them.</summary>
    public double EssentialShare { get; init; } = 0.85;

    /// <summary>Gets what a game with nothing required keeps of its score when two seeds share it, which may be by chance.</summary>
    public double PairFloor { get; init; } = 0.25;

    /// <summary>Gets the same when three or more seeds share it.</summary>
    public double EssentialFloor { get; init; } = 0.05;

    /// <summary>Gets the most the user's overall taste raises a game, or lowers it, many times over.</summary>
    public double TasteLimit { get; init; } = 1.5;

    /// <summary>Gets how much of the overall taste is what appraised games like it were thought of, the rest being what the notes say.</summary>
    public double NeighborShare { get; init; } = 0.3;

    /// <summary>Gets how many times over a descriptor the group wants more of raises a game that has it in full.</summary>
    public double FavorWeight { get; init; } = 2.5;

    /// <summary>Gets the most the descriptors the group wants more of raise a game, many times over.</summary>
    public double FavorLimit { get; init; } = 6;

    /// <summary>Gets what a game for adults only keeps of its score where no seed is one.</summary>
    public double AdultShare { get; init; } = 0.15;

    /// <summary>Gets what a game built on sexual content keeps of its score where no seed has any.</summary>
    public double SexualShare { get; init; } = 0.5;

    /// <summary>Gets the most a game loses for being built on things no seed has at all.</summary>
    public double ForeignShare { get; init; } = 0.3;

    /// <summary>Gets how many times over a descriptor set to the most by hand raises a game that has it in full.</summary>
    public double SetWeight { get; init; } = 4;

    /// <summary>Gets the most the descriptors set by hand raise a game, or lower it, many times over.</summary>
    public double SetLimit { get; init; } = 20;
}
