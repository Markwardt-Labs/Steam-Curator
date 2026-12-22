namespace Markwardt.SteamCurator;

/// <summary>Measures how like the seeds games are by their store tags.</summary>
internal interface ITagLikeness
{
    /// <summary>
    /// Measures each game's likeness to the two seeds it is most like, going by the tags they share, where a tag few of the
    /// games have says more.
    /// </summary>
    /// <param name="games">The tags of each game.</param>
    /// <param name="seeds">The tags of each seed.</param>
    /// <returns>For each game its likeness, from zero to one for the most alike, or one for all where there is nothing to go by.</returns>
    IReadOnlyList<double> Measure(IReadOnlyList<IReadOnlyList<int>> games, IReadOnlyList<IReadOnlyList<int>> seeds);
}

/// <inheritdoc cref="ITagLikeness" />
internal sealed class TagLikeness : ITagLikeness
{
    private readonly int nearest = 2;

    /// <inheritdoc />
    public IReadOnlyList<double> Measure(IReadOnlyList<IReadOnlyList<int>> games, IReadOnlyList<IReadOnlyList<int>> seeds)
    {
        Dictionary<int, int> counts = games.SelectMany(x => x.Distinct()).CountBy(x => x).ToDictionary();
        double Rarity(int tag)
            => Math.Log((games.Count + 1.0) / (counts.GetValueOrDefault(tag) + 1.0));

        double Alike(IReadOnlyList<int> first, IReadOnlyList<int> second)
        {
            double either = first.Union(second).Sum(Rarity);
            return either <= 0 ? 0 : first.Intersect(second).Sum(Rarity) / either;
        }

        List<double> alike = games.Select(game => seeds.Select(seed => Alike(game, seed)).OrderDescending().Take(nearest).DefaultIfEmpty().Average()).ToList();
        double most = alike.DefaultIfEmpty().Max();
        return most <= 0 ? alike.Select(_ => 1.0).ToList() : alike.Select(x => x / most).ToList();
    }
}
