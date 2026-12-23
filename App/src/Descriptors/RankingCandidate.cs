namespace Markwardt.SteamCurator;

/// <summary>A game to be placed by its descriptors.</summary>
/// <param name="AppId">The game.</param>
/// <param name="Merit">What speaks for it besides its reviews and descriptors.</param>
/// <param name="Reception">What its reviews multiply its score by.</param>
internal sealed record RankingCandidate(uint AppId, double Merit, double Reception)
{
    /// <summary>Gets its store tags.</summary>
    public IReadOnlyList<int> Tags { get; init; } = [];

    /// <summary>Gets whether the store marks it as for adults only.</summary>
    public bool IsAdult { get; init; }

    /// <summary>Gets how it stood before it was described. Only its size beside the other candidates' counts.</summary>
    public double Prior { get; init; }
}
