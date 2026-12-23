namespace Markwardt.SteamCurator.Tests;

/// <summary>Makes groups of games that belong together, as a seed group's added games do, for the benchmarks.</summary>
internal sealed class BenchmarkGroups
{
    /// <summary>
    /// Makes groups, each of a game taken by chance and those most like it. No game is in two groups, and a game without
    /// enough that are like it begins none.
    /// </summary>
    /// <param name="games">The games to make them of.</param>
    /// <param name="likeness">How alike two games are.</param>
    /// <param name="bar">How alike a game must be to the first of its group.</param>
    /// <param name="count">The most groups.</param>
    /// <param name="size">The games in each.</param>
    /// <param name="chance">Orders the games a group may begin with.</param>
    /// <returns>The groups, the first game of each being the one it began with.</returns>
    public IReadOnlyList<IReadOnlyList<uint>> Make(IReadOnlyList<uint> games, Func<uint, uint, double> likeness, double bar, int count, int size, Random chance)
    {
        List<IReadOnlyList<uint>> groups = [];
        HashSet<uint> taken = [];
        foreach (uint first in games.Order().OrderBy(_ => chance.Next()).ToList())
        {
            if (groups.Count >= count)
            {
                break;
            }

            if (taken.Contains(first))
            {
                continue;
            }

            List<uint> near = games.Where(x => x != first && !taken.Contains(x))
                .Select(x => (Game: x, Likeness: likeness(first, x)))
                .Where(x => x.Likeness >= bar)
                .OrderByDescending(x => x.Likeness)
                .ThenBy(x => x.Game)
                .Take(size - 1)
                .Select(x => x.Game)
                .ToList();
            if (near.Count == size - 1)
            {
                List<uint> group = [first, .. near];
                taken.UnionWith(group);
                groups.Add(group);
            }
        }

        return groups;
    }

    /// <summary>Gets how alike two games are by their foremost store tags, those fewer of the games have counting for more.</summary>
    /// <param name="games">The games.</param>
    /// <param name="info">Their store information.</param>
    /// <returns>From 0 to 1.</returns>
    public Func<uint, uint, double> ByTags(IReadOnlyList<uint> games, IReadOnlyDictionary<uint, StoreGame> info)
    {
        Dictionary<uint, HashSet<int>> tags = games.Distinct().ToDictionary(x => x, x => info[x].TagIds.Take(10).ToHashSet());
        Dictionary<int, int> counts = tags.Values.SelectMany(x => x).CountBy(x => x).ToDictionary();

        double Rarity(int tag)
            => Math.Log((tags.Count + 1.0) / (counts.GetValueOrDefault(tag) + 1.0));

        return (first, second) =>
        {
            double either = tags[first].Union(tags[second]).Sum(Rarity);
            return either <= 0 ? 0 : tags[first].Intersect(tags[second]).Sum(Rarity) / either;
        };
    }
}
