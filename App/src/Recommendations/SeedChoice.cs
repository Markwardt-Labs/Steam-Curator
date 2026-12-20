namespace Markwardt.SteamCurator;

/// <summary>Which games the recommendations are drawn from. By default, as many of each positive appraisal as are usually drawn.</summary>
internal sealed record SeedChoice
{
    /// <summary>Gets how many games of each appraisal are drawn at random, best first.</summary>
    public IReadOnlyList<(Appraisal Appraisal, int Count)> Shares { get; init; } = [(Appraisal.Favorite, 12), (Appraisal.Love, 6), (Appraisal.Like, 4)];

    /// <summary>Gets the games that are always drawn from, whatever their appraisal and whatever the filters say, on top of those drawn at random.</summary>
    public IReadOnlyList<IGameEntry> Added { get; init; } = [];

    /// <summary>Gets the games that are never drawn at random.</summary>
    public IReadOnlySet<uint> Removed { get; init; } = new HashSet<uint>();
}
