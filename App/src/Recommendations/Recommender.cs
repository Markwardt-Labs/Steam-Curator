namespace Markwardt.SteamCurator;

/// <summary>Finds games similar to those the user appraised highest.</summary>
internal interface IRecommender
{
    /// <summary>
    /// Draws the games of each seed group and suggests, for each, released games from those Steam considers similar to them that
    /// pass the group's filters. The suggestions the user is likeliest to enjoy come first, give or take a little chance.
    /// </summary>
    /// <param name="appraised">Every appraised game.</param>
    /// <param name="dismissed">The games dismissed without an appraisal, with the store's information where it is known.</param>
    /// <param name="tracked">The games tracked without an appraisal, with the store's information where it is known.</param>
    /// <param name="plan">The seed groups.</param>
    /// <param name="tree">The descriptors there are.</param>
    /// <param name="descriptions">What every described game was found to be like, by which games are drawn.</param>
    /// <param name="isExcluded">Tells which games must not be suggested.</param>
    /// <param name="country">The two letter country code the store is viewed from.</param>
    /// <param name="progress">Receives what is being done.</param>
    /// <param name="cancellation">Abandons the search.</param>
    /// <returns>The suggestions of each group.</returns>
    /// <exception cref="SteamStoreException">Nothing at all could be read from the store.</exception>
    Task<RecommendationResult> Recommend(
        IReadOnlyList<IGameEntry> appraised,
        IReadOnlyList<IGameEntry> dismissed,
        IReadOnlyList<IGameEntry> tracked,
        RecommendationPlan plan,
        DescriptorTree tree,
        IReadOnlyDictionary<uint, GameDescription> descriptions,
        Func<uint, bool> isExcluded,
        string country,
        IProgress<string>? progress = null,
        CancellationToken cancellation = default);
}

/// <inheritdoc />
/// <param name="store">Finds similar games.</param>
/// <param name="cache">Keeps the similar games between searches.</param>
/// <param name="random">Chooses the games drawn from and unsettles the ranking.</param>
internal sealed class Recommender(ISteamStore store, ISimilarCache cache, Random random) : IRecommender
{
    private readonly int similarCount = 200;

    // The store can only narrow similar games by tag, so a type filter needs more of them to pick from.
    private readonly int similarCountNarrowed = 500;

    // Only this much of a match's worth depends on how close it is, so that the number of matches is what counts.
    private readonly double closenessShare = 0.25;

    // How far down a list of similar games closeness has halved.
    private readonly double halfClosenessPosition = 25;

    private readonly SeedDrawer drawer = new(random);
    private readonly ReviewReception reception = new();
    private readonly TagLikeness likeness = new();

    // How much being like the seeds by tags counts, and how much of a score the least alike keeps before that.
    private readonly double likenessPower = 2;
    private readonly double likenessFloor = 0.3;

    // The most that chance raises or lowers a score, as a share of it.
    private readonly double chanceShare = 0.1;

    // The most that being like the games the user likes raises a score, and that being more like those they dislike than like
    // those they like lowers it.
    private readonly double affinityShare = 0.5;
    private readonly double aversionShare = 0.4;

    // How little that counts once a game is ordered by its descriptors.
    private readonly double meritTasteShare = 0.1;

    // The most that being in every list of similar games kept lowers a score, as a share of it, and how many lists must be kept
    // before it counts.
    private readonly double commonShare = 0.4;
    private readonly int commonLists = 8;

    // Of the games listed before a game, each of the last ones that were most like the same seed, beyond a fair share of them,
    // lowers its score by this share, and so spreads out what a list begins with.
    private readonly double crowdingShare = 0.05;
    private readonly int crowdingMemory = 12;
    private readonly int crowdingAllowance = 2;
    private readonly int crowdingWindow = 40;
    private readonly int failureLimit = 3;

    /// <inheritdoc />
    public async Task<RecommendationResult> Recommend(
        IReadOnlyList<IGameEntry> appraised,
        IReadOnlyList<IGameEntry> dismissed,
        IReadOnlyList<IGameEntry> tracked,
        RecommendationPlan plan,
        DescriptorTree tree,
        IReadOnlyDictionary<uint, GameDescription> descriptions,
        Func<uint, bool> isExcluded,
        string country,
        IProgress<string>? progress = null,
        CancellationToken cancellation = default)
    {
        TasteProfile profile = new(appraised, dismissed, tracked);
        SteamStoreException? failure = null;

        // An added game need not be one whose information is at hand, without which its tags say nothing.
        uint[] unknown = plan.Groups.SelectMany(x => x.Added).Where(x => x.Info is null).Select(x => x.AppId).Distinct().ToArray();
        if (unknown.Length > 0)
        {
            try
            {
                Dictionary<uint, StoreGame> read = (await store.GetGames(unknown, country, cancellation)).DistinctBy(x => x.AppId).ToDictionary(x => x.AppId);
                foreach (IGameEntry entry in plan.Groups.SelectMany(x => x.Added).Where(x => x.Info is null))
                {
                    entry.Info = read.GetValueOrDefault(entry.AppId);
                }
            }
            catch (SteamStoreException exception)
            {
                failure = exception;
            }
        }

        cancellation.ThrowIfCancellationRequested();
        IReadOnlyList<IReadOnlyList<IGameEntry>> seeds = drawer.Draw(plan, appraised, new GameCloseness(tree, descriptions, profile));
        HashSet<uint> skipped = appraised.Concat(seeds.SelectMany(x => x)).Select(x => x.AppId).ToHashSet();
        DateOnly today = DateOnly.FromDateTime(DateTime.Now);
        List<Dictionary<uint, (StoreGame Game, List<(IGameEntry Seed, double Score)> Sources)>> found = [];
        int succeeded = 0;
        int failedInARow = 0;

        for (int group = 0; group < plan.Groups.Count; group++)
        {
            found.Add([]);
            GameFilter filter = plan.Groups[group].Filter;
            int count = filter.IsNarrowed ? similarCountNarrowed : similarCount;
            string narrowing = filter.IncludedTags.Count + filter.ExcludedTags.Count == 0
                ? string.Empty
                : $"{string.Join(',', filter.IncludedTags.Order())}|{string.Join(',', filter.ExcludedTags.Order())}";
            if (seeds[group].Count > 0)
            {
                progress?.Report($"Finding games for group {group + 1} of {plan.Groups.Count}...");
            }

            for (int i = 0; i < seeds[group].Count && failedInARow < failureLimit; i++)
            {
                IGameEntry seed = seeds[group][i];
                IReadOnlyList<StoreGame> similar;
                try
                {
                    similar = await Similar(seed.AppId, filter.IncludedTags, filter.ExcludedTags, narrowing, count, country, cancellation);
                }
                catch (SteamStoreException exception)
                {
                    failure = exception;
                    failedInARow++;
                    continue;
                }

                cancellation.ThrowIfCancellationRequested();
                succeeded++;
                failedInARow = 0;
                for (int position = 0; position < similar.Count; position++)
                {
                    // Checked here as well, because the store only excludes a tag when it is among a game's foremost ones.
                    StoreGame game = similar[position];
                    if (skipped.Contains(game.AppId) || isExcluded(game.AppId) || game.IsComingSoon || !filter.Passes(game, today))
                    {
                        continue;
                    }

                    if (!found[group].TryGetValue(game.AppId, out (StoreGame Game, List<(IGameEntry Seed, double Score)> Sources) candidate))
                    {
                        candidate = (game, []);
                        found[group].Add(game.AppId, candidate);
                    }

                    double closeness = 1 / (1 + (position / halfClosenessPosition));
                    candidate.Sources.Add((seed, Weight(seed.Appraisal) * (1 - closenessShare + (closenessShare * closeness))));
                }
            }
        }

        if (succeeded == 0 && failure is not null && seeds.Any(x => x.Count > 0))
        {
            throw failure;
        }

        SimilarFrequencies frequencies = await cache.Count(country, cancellation);
        List<GroupResult> groups = [];
        for (int group = 0; group < plan.Groups.Count; group++)
        {
            HashSet<uint> added = plan.Groups[group].Added.Select(x => x.AppId).ToHashSet();
            groups.Add(new()
            {
                Games = Rank([.. found[group].Values], seeds[group], added, frequencies, profile),
                Seeds = seeds[group].Select(x => x.AppId).ToList(),
                Added = seeds[group].Select(x => x.AppId).Where(added.Contains).ToList(),
                SeedTags = seeds[group].Select(x => x.Info?.TagIds ?? []).ToList(),
                Filter = plan.Groups[group].Filter
            });
        }

        return new()
        {
            Groups = groups,
            Appraisals = appraised.Where(x => x.Appraisal is not null).DistinctBy(x => x.AppId).ToDictionary(x => x.AppId, x => x.Appraisal!.Value),
            Problem = failure is null ? null : $"Some similar games could not be read, so these suggestions are incomplete. {failure.Message}"
        };
    }

    private List<Recommendation> Rank(
        List<(StoreGame Game, List<(IGameEntry Seed, double Score)> Sources)> candidates,
        IReadOnlyList<IGameEntry> seeds,
        HashSet<uint> added,
        SimilarFrequencies frequencies,
        ITasteProfile profile)
    {
        IReadOnlyList<double> alike = likeness.Measure(candidates.Select(x => x.Game.TagIds).ToList(), seeds.Select(x => x.Info?.TagIds ?? []).ToList());
        List<(Recommendation Recommendation, uint Lead)> scored = candidates
            .Select((x, index) =>
            {
                double chance = 1 + (chanceShare * ((2 * random.NextDouble()) - 1));
                double common = frequencies.Lists < commonLists ? 1 : 1 - (commonShare * Math.Min(1, frequencies.Games.GetValueOrDefault(x.Game.AppId) / (double)frequencies.Lists));
                double similarity = x.Sources.Sum(source => source.Score) * common * chance;

                // What liked and disliked games share says nothing, so only being more like the disliked ones counts against a game.
                double affinity = profile.Affinity(x.Game.TagIds);
                double aversion = Math.Max(0, profile.Aversion(x.Game.TagIds) - affinity);
                double taste = 1 + (affinityShare * affinity) - (aversionShare * aversion);
                Recommendation recommendation = new()
                {
                    Game = x.Game,
                    Score = similarity * reception.Factor(x.Game) * taste * Math.Pow(likenessFloor + alike[index], likenessPower),
                    Merit = similarity * (1 + (meritTasteShare * Math.Clamp(affinity - aversion, -1, 1))),
                    SimilarTo = x.Sources.Where(source => added.Contains(source.Seed.AppId)).OrderByDescending(source => source.Score).Select(source => source.Seed.Name).ToList()
                };
                return (recommendation, x.Sources.OrderByDescending(source => source.Score).First().Seed.AppId);
            })
            .OrderByDescending(x => x.recommendation.Score)
            .ThenBy(x => x.recommendation.Game.Name, StringComparer.CurrentCultureIgnoreCase)
            .ToList();
        return Spread(scored, seeds.Count);
    }

    // From the cache if it has them, which saves asking, and otherwise from the store.
    private async Task<IReadOnlyList<StoreGame>> Similar(
        uint appId, IReadOnlyList<int> included, IReadOnlyList<int> excluded, string narrowing, int count, string country, CancellationToken cancellation)
    {
        IReadOnlyList<StoreGame>? kept = await cache.Load(appId, country, count, narrowing, cancellation);
        if (kept is not null)
        {
            return kept;
        }

        IReadOnlyList<StoreGame> similar = await store.GetSimilar(appId, included, excluded, count, country, cancellation);
        await cache.Save(appId, country, count, narrowing, similar, cancellation);
        return similar;
    }

    // Puts the best first, but lets a game wait a little when the games just before it were most like the same seed.
    private List<Recommendation> Spread(List<(Recommendation Recommendation, uint Lead)> scored, int seedCount)
    {
        int allowed = Math.Max(crowdingAllowance, crowdingMemory / Math.Max(1, seedCount));
        List<Recommendation> ranked = [];
        Queue<uint> recent = new();
        List<(Recommendation Recommendation, uint Lead)> waiting = [.. scored];
        while (waiting.Count > 0)
        {
            int chosen = 0;
            double chosenScore = double.MinValue;
            for (int i = 0; i < Math.Min(crowdingWindow, waiting.Count); i++)
            {
                uint lead = waiting[i].Lead;
                double score = waiting[i].Recommendation.Score * Math.Pow(1 - crowdingShare, Math.Max(0, recent.Count(x => x == lead) - allowed));
                if (score > chosenScore)
                {
                    chosen = i;
                    chosenScore = score;
                }
            }

            (Recommendation recommendation, uint seed) = waiting[chosen];
            waiting.RemoveAt(chosen);
            recent.Enqueue(seed);
            if (recent.Count > crowdingMemory)
            {
                recent.Dequeue();
            }

            ranked.Add(recommendation);
        }

        return ranked;
    }

    private double Weight(Appraisal? appraisal)
        => appraisal switch
        {
            Appraisal.Favorite => 4,
            Appraisal.Love => 2,
            _ => 1
        };
}
