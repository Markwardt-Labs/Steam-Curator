namespace Markwardt.SteamCurator;

/// <summary>Draws the games each seed group finds suggestions from.</summary>
internal interface ISeedDrawer
{
    /// <summary>
    /// Draws games appraised Favorite or Love for each group, no game for two. A group with added games draws games very similar
    /// to one of them, and a group without draws one at random, among those with the descriptors it wants more of where any has
    /// them, and then games very similar to that one. A group that finds no more games similar enough draws fewer. A group
    /// draws none of the games it is to be less like.
    /// </summary>
    /// <param name="plan">The groups and the games never to be drawn.</param>
    /// <param name="appraised">Every appraised game.</param>
    /// <param name="closeness">Tells how similar games are.</param>
    /// <returns>The seeds of each group, in the order of the groups, the added games first.</returns>
    IReadOnlyList<IReadOnlyList<IGameEntry>> Draw(RecommendationPlan plan, IReadOnlyList<IGameEntry> appraised, IGameCloseness closeness);
}

/// <inheritdoc />
/// <param name="random">Chooses the games.</param>
internal sealed class SeedDrawer(Random random) : ISeedDrawer
{
    // Of the next games a group could begin with, the one least like those of the other groups is taken.
    private readonly int anchorWindow = 6;

    // A game is drawn from among this many of the closest to the one it is drawn for.
    private readonly int closest = 10;

    /// <inheritdoc />
    public IReadOnlyList<IReadOnlyList<IGameEntry>> Draw(RecommendationPlan plan, IReadOnlyList<IGameEntry> appraised, IGameCloseness closeness)
    {
        List<List<IGameEntry>> seeds = plan.Groups.Select(x => x.Added.DistinctBy(y => y.AppId).Where(y => !plan.Removed.Contains(y.AppId)).ToList()).ToList();
        HashSet<uint> taken = [.. plan.Removed, .. seeds.SelectMany(x => x).Select(x => x.AppId)];
        List<IGameEntry> pool = appraised.Where(x => x.Appraisal is Appraisal.Favorite or Appraisal.Love && !taken.Contains(x.AppId)).DistinctBy(x => x.AppId).ToList();

        // Those with games added draw first, as they have the less to choose from.
        foreach (int group in Enumerable.Range(0, plan.Groups.Count).OrderBy(x => seeds[x].Count == 0))
        {
            GameFilter filter = plan.Groups[group].Filter;
            HashSet<uint> rejected = [.. plan.Groups[group].Rejected.Select(x => x.AppId)];
            List<IGameEntry> own = pool.Where(x => !rejected.Contains(x.AppId) && filter.MatchesType(x.Info?.TagIds ?? [], x.Info?.Traits ?? GameTraits.None)).ToList();
            int draws = plan.Groups[group].Draws;
            IReadOnlyList<IGameEntry> drawn = seeds[group].Count > 0
                ? Near(seeds[group].ToList(), own, draws, closeness)
                : FromAnchor(own, draws, plan.Groups[group].Favored, seeds.Where((_, i) => i != group).SelectMany(x => x).ToList(), closeness);
            seeds[group].AddRange(drawn);
            pool.RemoveAll(drawn.Contains);
        }

        return seeds.Cast<IReadOnlyList<IGameEntry>>().ToList();
    }

    private List<IGameEntry> FromAnchor(List<IGameEntry> own, int draws, IReadOnlyList<int> favored, List<IGameEntry> others, IGameCloseness closeness)
    {
        if (draws <= 0 || own.Count == 0)
        {
            return [];
        }

        List<IGameEntry> wanted = favored.Count == 0 ? [] : own.Where(x => closeness.Has(x, favored) > 0).ToList();
        IGameEntry anchor = (wanted.Count > 0 ? wanted : own).OrderBy(_ => random.NextDouble())
            .Take(anchorWindow)
            .MinBy(x => others.Count == 0 ? 0 : others.Max(other => closeness.Between(x, other)))!;
        own.Remove(anchor);
        return [anchor, .. Near([anchor], own, draws - 1, closeness)];
    }

    // The games near each of the given ones take turns, so that none has all the draws to itself.
    private List<IGameEntry> Near(List<IGameEntry> centers, List<IGameEntry> own, int draws, IGameCloseness closeness)
    {
        List<IGameEntry> drawn = [];
        int turn = 0;
        while (drawn.Count < draws)
        {
            IGameEntry? chosen = null;
            for (int tried = 0; tried < centers.Count && chosen is null; tried++)
            {
                IGameEntry center = centers[turn++ % centers.Count];
                List<IGameEntry> near = own.Select(x => (Game: x, Closeness: closeness.Between(center, x)))
                    .Where(x => x.Closeness >= 1)
                    .OrderByDescending(x => x.Closeness)
                    .Take(closest)
                    .Select(x => x.Game)
                    .ToList();
                chosen = near.Count == 0 ? null : near[Math.Min(near.Count - 1, (int)(random.NextDouble() * near.Count))];
            }

            if (chosen is null)
            {
                break;
            }

            own.Remove(chosen);
            drawn.Add(chosen);
        }

        return drawn;
    }
}
