namespace Markwardt.SteamCurator;

/// <summary>Chooses which of the user's games the AI reads before it makes or changes the tree.</summary>
internal interface ITreeSampler
{
    /// <summary>
    /// Pairs unwanted games with the wanted ones their store tags make them most like, which show what tags cannot tell
    /// apart.
    /// </summary>
    /// <param name="games">The user's games.</param>
    /// <returns>The pairs, the most alike first, no game in two.</returns>
    IReadOnlyList<(EvidenceGame Wanted, EvidenceGame Unwanted)> Contrast(IReadOnlyList<EvidenceGame> games);

    /// <summary>
    /// Chooses the games to read: those of the pairs, those the user wrote of, and then those they wanted or did not want
    /// most firmly.
    /// </summary>
    /// <param name="games">The user's games.</param>
    /// <param name="noted">The games the user wrote of.</param>
    /// <returns>The games chosen.</returns>
    IReadOnlyList<uint> Choose(IReadOnlyList<EvidenceGame> games, IReadOnlyCollection<uint> noted);
}

/// <inheritdoc />
internal sealed class TreeSampler : ITreeSampler
{
    private readonly int pairs = 15;
    private readonly int notedLimit = 20;
    private readonly int wantedLimit = 50;
    private readonly int unwantedLimit = 30;

    // Fewer tags than this say too little to pair by, and less alike than this is not alike.
    private readonly int fewestTags = 3;
    private readonly double alike = 0.35;

    /// <inheritdoc />
    public IReadOnlyList<(EvidenceGame Wanted, EvidenceGame Unwanted)> Contrast(IReadOnlyList<EvidenceGame> games)
    {
        List<EvidenceGame> judged = games.Where(x => x.IsWanted is not null && x.Tags.Count >= fewestTags).DistinctBy(x => x.AppId).ToList();

        // A tag few of the games have says more about two that share it.
        Dictionary<string, double> weights = judged.SelectMany(x => x.Tags.Distinct())
            .CountBy(x => x)
            .ToDictionary(x => x.Key, x => Math.Log((judged.Count + 1.0) / x.Value));
        List<(EvidenceGame Game, HashSet<string> Tags, double Weight)> wanted = judged.Where(x => x.IsWanted == true).Select(Weighed).ToList();
        HashSet<uint> paired = [];
        List<(EvidenceGame Wanted, EvidenceGame Unwanted, double Alike)> found = [];
        foreach ((EvidenceGame unwanted, HashSet<string> tags, double weight) in judged.Where(x => x.IsWanted == false).OrderByDescending(x => x.Strength).Select(Weighed))
        {
            (EvidenceGame? Game, double Alike) closest = (null, 0);
            foreach ((EvidenceGame other, HashSet<string> otherTags, double otherWeight) in wanted)
            {
                if (paired.Contains(other.AppId))
                {
                    continue;
                }

                double both = 0;
                foreach (string tag in tags)
                {
                    if (otherTags.Contains(tag))
                    {
                        both += weights[tag];
                    }
                }

                double either = weight + otherWeight - both;
                if (either > 0 && both / either > closest.Alike)
                {
                    closest = (other, both / either);
                }
            }

            if (closest.Game is not null && closest.Alike >= alike)
            {
                paired.Add(closest.Game.AppId);
                found.Add((closest.Game, unwanted, closest.Alike));
            }
        }

        return found.OrderByDescending(x => x.Alike).Take(pairs).Select(x => (x.Wanted, x.Unwanted)).ToList();

        (EvidenceGame Game, HashSet<string> Tags, double Weight) Weighed(EvidenceGame game)
        {
            HashSet<string> tags = [.. game.Tags];
            return (game, tags, tags.Sum(x => weights[x]));
        }
    }

    /// <inheritdoc />
    public IReadOnlyList<uint> Choose(IReadOnlyList<EvidenceGame> games, IReadOnlyCollection<uint> noted)
    {
        HashSet<uint> written = [.. noted];
        HashSet<uint> chosen = [.. Contrast(games).SelectMany(x => new[] { x.Wanted.AppId, x.Unwanted.AppId })];
        chosen.UnionWith(games.Where(x => written.Contains(x.AppId)).OrderByDescending(x => x.Strength).Select(x => x.AppId).Distinct().Take(notedLimit));
        Fill(true, wantedLimit);
        Fill(false, unwantedLimit);

        // Before any verdict is one way or the other, what there is stands in.
        if (chosen.Count == 0)
        {
            chosen.UnionWith(games.Select(x => x.AppId).Take(wantedLimit));
        }

        return [.. chosen];

        void Fill(bool isWanted, int limit)
        {
            List<EvidenceGame> side = games.Where(x => x.IsWanted == isWanted).ToList();
            int room = limit - side.Count(x => chosen.Contains(x.AppId));
            chosen.UnionWith(side.Where(x => !chosen.Contains(x.AppId)).OrderByDescending(x => x.Strength).Select(x => x.AppId).Distinct().Take(Math.Max(0, room)));
        }
    }
}
