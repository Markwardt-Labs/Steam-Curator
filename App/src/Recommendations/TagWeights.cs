namespace Markwardt.SteamCurator;

/// <summary>How much store tags count in the order of suggestions before they are described.</summary>
internal sealed record TagWeights
{
    /// <summary>Gets the power likeness to the seeds by tags is raised to.</summary>
    public double LikenessPower { get; init; } = 2;

    /// <summary>Gets what is added to that likeness first, so that the least alike keeps some of its score.</summary>
    public double LikenessFloor { get; init; } = 0.3;

    /// <summary>Gets the most that being like the games the user likes raises a score.</summary>
    public double AffinityShare { get; init; } = 0.5;

    /// <summary>Gets the most that being more like the games the user dislikes than like those they like lowers it.</summary>
    public double AversionShare { get; init; } = 0.4;
}
