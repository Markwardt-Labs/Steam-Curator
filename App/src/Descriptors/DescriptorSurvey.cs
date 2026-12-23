namespace Markwardt.SteamCurator;

/// <summary>Counts which games descriptors are found on.</summary>
internal interface IDescriptorSurvey
{
    /// <summary>Counts the games each content descriptor is a significant part of.</summary>
    /// <param name="tree">The descriptors.</param>
    /// <param name="descriptions">What games were found to be like.</param>
    /// <param name="wanted">Whether the user wants each game they have said so of.</param>
    /// <returns>The counts, leaving out descriptors no game was checked for.</returns>
    IReadOnlyDictionary<int, DescriptorUsage> Count(DescriptorTree tree, IReadOnlyCollection<GameDescription> descriptions, IReadOnlyDictionary<uint, bool> wanted);

    /// <summary>
    /// Finds pairs of content descriptors found on nearly the same games, which may mean the same. One and a finer kind of it
    /// are not such a pair.
    /// </summary>
    /// <param name="tree">The descriptors.</param>
    /// <param name="descriptions">What games were found to be like.</param>
    /// <returns>The pairs, the most alike first.</returns>
    IReadOnlyList<(int First, int Second)> Overlaps(DescriptorTree tree, IReadOnlyCollection<GameDescription> descriptions);

    /// <summary>Tells whether two descriptors are found on nearly the same games.</summary>
    /// <param name="first">The games one is found on.</param>
    /// <param name="second">The games the other is found on.</param>
    /// <returns>Whether they are, which too few games cannot tell.</returns>
    bool IsAlike(IReadOnlySet<uint> first, IReadOnlySet<uint> second);
}

/// <inheritdoc />
internal sealed class DescriptorSurvey : IDescriptorSurvey
{
    // The share of the games either has that both must, and the fewest games that say anything.
    private readonly double alike = 0.85;
    private readonly int fewest = 4;
    private readonly double counted = 0.7;
    private readonly int pairsTold = 30;
    private readonly DescriptorMeasure measure = new();

    /// <inheritdoc />
    public IReadOnlyDictionary<int, DescriptorUsage> Count(DescriptorTree tree, IReadOnlyCollection<GameDescription> descriptions, IReadOnlyDictionary<uint, bool> wanted)
    {
        Dictionary<int, Descriptor> known = tree.Descriptors.ToDictionary(x => x.Id);
        Dictionary<int, HashSet<uint>> found = Found(known, descriptions);
        Dictionary<int, int> seen = [];
        foreach (GameDescription description in descriptions)
        {
            HashSet<int> asked = [.. description.Ratings.Keys.Where(known.ContainsKey)];
            asked.UnionWith(asked.SelectMany(x => known.Ancestors(x)).ToList());
            foreach (int id in asked)
            {
                seen[id] = seen.GetValueOrDefault(id) + 1;
            }
        }

        return tree.Descriptors.Where(x => x.Kind == DescriptorKind.Content && seen.ContainsKey(x.Id)).ToDictionary(x => x.Id, x =>
        {
            HashSet<uint> games = found.GetValueOrDefault(x.Id) ?? [];
            return new DescriptorUsage
            {
                Fits = games.Count,
                Checked = seen[x.Id],
                Wanted = games.Count(game => wanted.TryGetValue(game, out bool isWanted) && isWanted),
                Unwanted = games.Count(game => wanted.TryGetValue(game, out bool isWanted) && !isWanted)
            };
        });
    }

    /// <inheritdoc />
    public IReadOnlyList<(int First, int Second)> Overlaps(DescriptorTree tree, IReadOnlyCollection<GameDescription> descriptions)
    {
        Dictionary<int, Descriptor> known = tree.Descriptors.ToDictionary(x => x.Id);
        List<(int Id, HashSet<uint> Games)> found = Found(known, descriptions)
            .Where(x => known[x.Key].Kind == DescriptorKind.Content && x.Value.Count >= fewest)
            .Select(x => (x.Key, x.Value))
            .OrderBy(x => x.Key)
            .ToList();
        List<(int First, int Second, double Share)> pairs = [];
        for (int i = 0; i < found.Count; i++)
        {
            for (int j = i + 1; j < found.Count; j++)
            {
                (int first, HashSet<uint> one) = found[i];
                (int second, HashSet<uint> other) = found[j];
                if (IsAlike(one, other) && !known.Ancestors(first).Contains(second) && !known.Ancestors(second).Contains(first))
                {
                    pairs.Add((first, second, Share(one, other)));
                }
            }
        }

        return pairs.OrderByDescending(x => x.Share).Take(pairsTold).Select(x => (x.First, x.Second)).ToList();
    }

    /// <inheritdoc />
    public bool IsAlike(IReadOnlySet<uint> first, IReadOnlySet<uint> second)
        => first.Count >= fewest && second.Count >= fewest && Share(first, second) >= alike;

    private double Share(IReadOnlySet<uint> first, IReadOnlySet<uint> second)
    {
        int both = first.Count(second.Contains);
        return (double)both / (first.Count + second.Count - both);
    }

    // The games each descriptor is a significant part of.
    private Dictionary<int, HashSet<uint>> Found(Dictionary<int, Descriptor> known, IReadOnlyCollection<GameDescription> descriptions)
    {
        Dictionary<int, HashSet<uint>> found = [];
        foreach (GameDescription description in descriptions)
        {
            foreach ((int id, double strength) in measure.Has(description, known))
            {
                if (strength >= counted)
                {
                    if (!found.TryGetValue(id, out HashSet<uint>? games))
                    {
                        found[id] = games = [];
                    }

                    games.Add(description.AppId);
                }
            }
        }

        return found;
    }
}
