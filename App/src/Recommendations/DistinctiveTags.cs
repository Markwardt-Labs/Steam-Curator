namespace Markwardt.SteamCurator;

/// <summary>Picks the store tags that best say what a few games are, to search the store by.</summary>
internal interface IDistinctiveTags
{
    /// <summary>Picks the tags most of the games have among their foremost, the rarer among all games the better.</summary>
    /// <param name="games">The tags of each game.</param>
    /// <param name="all">The tags of each game the user knows, which tell how common a tag is.</param>
    /// <param name="count">The most tags to give.</param>
    /// <returns>The tags, the most telling first.</returns>
    IReadOnlyList<int> Pick(IReadOnlyList<IReadOnlyList<int>> games, IReadOnlyList<IReadOnlyList<int>> all, int count);
}

/// <inheritdoc />
internal sealed class DistinctiveTags : IDistinctiveTags
{
    // How many of a game's foremost tags are considered, and how fast the weight of a tag falls with its place.
    private readonly int considered = 10;
    private readonly double fall = 0.1;

    /// <inheritdoc />
    public IReadOnlyList<int> Pick(IReadOnlyList<IReadOnlyList<int>> games, IReadOnlyList<IReadOnlyList<int>> all, int count)
    {
        List<List<int>> foremost = games.Where(x => x.Count > 0).Select(x => x.Take(considered).ToList()).ToList();
        Dictionary<int, int> common = all.SelectMany(x => x.Distinct()).CountBy(x => x).ToDictionary();
        return foremost.SelectMany(x => x).Distinct()
            .Where(tag => 2 * foremost.Count(x => x.Contains(tag)) >= foremost.Count)
            .OrderByDescending(tag =>
            {
                double held = foremost.Sum(x => x.IndexOf(tag) is int place && place >= 0 ? 1 / (1 + (fall * place)) : 0) / foremost.Count;
                return held * held * Math.Log((all.Count + 2.0) / (common.GetValueOrDefault(tag) + 1.0));
            })
            .ThenBy(x => x)
            .Take(count)
            .ToList();
    }
}
