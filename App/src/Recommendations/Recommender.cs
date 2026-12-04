namespace Markwardt.SteamCurator;

/// <summary>Finds games similar to those the user appraised highest.</summary>
internal interface IRecommender
{
    /// <summary>
    /// Suggests released games from those Steam considers similar to a random set of the games appraised Like or higher
    /// that pass the filters, which apply to those games and to the suggestions alike. The suggestions the user is likeliest
    /// to enjoy come first, give or take a little chance.
    /// </summary>
    /// <param name="appraised">Every appraised game.</param>
    /// <param name="filters">What games are filtered by.</param>
    /// <param name="isExcluded">Tells which games must not be suggested.</param>
    /// <param name="country">The two letter country code the store is viewed from.</param>
    /// <param name="progress">Receives what is being done.</param>
    /// <param name="cancellation">Abandons the search.</param>
    /// <returns>The suggestions.</returns>
    /// <exception cref="SteamStoreException">Nothing at all could be read from the store.</exception>
    Task<RecommendationResult> Recommend(
        IReadOnlyList<IGameEntry> appraised,
        IRecommendationFilters filters,
        Func<uint, bool> isExcluded,
        string country,
        IProgress<string>? progress = null,
        CancellationToken cancellation = default);
}

/// <inheritdoc />
/// <param name="store">Finds similar games.</param>
/// <param name="random">Chooses the games drawn from and unsettles the ranking.</param>
internal sealed class Recommender(ISteamStore store, Random random) : IRecommender
{
    // How many games of each appraisal are drawn from, best first.
    private readonly (Appraisal Appraisal, int Count)[] seedShares = [(Appraisal.Favorite, 8), (Appraisal.Love, 4), (Appraisal.Like, 2)];
    private readonly int similarCount = 200;

    // The store can only narrow similar games by tag, so a type filter needs more of them to pick from.
    private readonly int similarCountNarrowed = 500;

    // Only this much of a match's worth depends on how close it is, so that the number of matches is what counts.
    private readonly double closenessShare = 0.25;

    // How far down a list of similar games closeness has halved.
    private readonly double halfClosenessPosition = 25;

    // Games with a smaller percentage of positive reviews than this lose score, the more the further below it.
    private readonly double unharmedPercent = 70;

    // The most that chance raises or lowers a score, as a share of it.
    private readonly double chanceShare = 0.1;
    private readonly int failureLimit = 3;

    /// <inheritdoc />
    public async Task<RecommendationResult> Recommend(
        IReadOnlyList<IGameEntry> appraised,
        IRecommendationFilters filters,
        Func<uint, bool> isExcluded,
        string country,
        IProgress<string>? progress = null,
        CancellationToken cancellation = default)
    {
        ITagFilter tags = filters.Tags;
        ITraitFilter traits = filters.Traits;
        List<IGameEntry> seeds = Pick(appraised.Where(x => tags.Matches(x.Info?.TagIds ?? []) && traits.Matches(x.Info?.Traits ?? GameTraits.None)).ToList());

        // Taken now, so that changing the filters during the search cannot mix two sets of them.
        IReadOnlyList<int> included = tags.Included;
        IReadOnlyList<int> excluded = tags.Excluded;
        GameTraits requiredTraits = traits.Included;
        GameTraits forbiddenTraits = traits.Excluded;
        bool isNarrowed = requiredTraits != GameTraits.None || forbiddenTraits != GameTraits.None;
        HashSet<uint> skipped = appraised.Select(x => x.AppId).ToHashSet();
        Dictionary<uint, (StoreGame Game, List<(string Seed, double Score)> Sources)> found = [];
        SteamStoreException? failure = null;
        int succeeded = 0;
        int failedInARow = 0;

        for (int i = 0; i < seeds.Count && failedInARow < failureLimit; i++)
        {
            IGameEntry seed = seeds[i];
            progress?.Report($"Finding games like {seed.Name} ({i + 1} of {seeds.Count})...");
            IReadOnlyList<StoreGame> similar;
            try
            {
                similar = await store.GetSimilar(seed.AppId, included, excluded, isNarrowed ? similarCountNarrowed : similarCount, country, cancellation);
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
            double weight = Weight(seed.Appraisal!.Value);
            for (int position = 0; position < similar.Count; position++)
            {
                StoreGame game = similar[position];

                // Checked here as well, because the store only excludes a tag when it is among a game's foremost ones.
                if (skipped.Contains(game.AppId) || isExcluded(game.AppId) || !(included.All(game.TagIds.Contains) && !excluded.Any(game.TagIds.Contains)
                    && (game.Traits & requiredTraits) == requiredTraits && (game.Traits & forbiddenTraits) == GameTraits.None))
                {
                    continue;
                }

                if (!found.TryGetValue(game.AppId, out (StoreGame Game, List<(string Seed, double Score)> Sources) candidate))
                {
                    candidate = (game, []);
                    found.Add(game.AppId, candidate);
                }

                double closeness = 1 / (1 + (position / halfClosenessPosition));
                candidate.Sources.Add((seed.Name, weight * (1 - closenessShare + (closenessShare * closeness))));
            }
        }

        if (succeeded == 0 && failure is not null)
        {
            throw failure;
        }

        return new()
        {
            SeedCount = seeds.Count,
            Problem = failure is null ? null : $"Some similar games could not be read, so these suggestions are incomplete. {failure.Message}",
            Games = found.Values
                .OrderByDescending(x => Score(x.Game, x.Sources.Sum(source => source.Score)))
                .ThenBy(x => x.Game.Name, StringComparer.CurrentCultureIgnoreCase)
                .Select(x => new Recommendation { Game = x.Game, SimilarTo = x.Sources.OrderByDescending(source => source.Score).Select(source => source.Seed).ToList() })
                .ToList()
        };
    }

    // Each appraisal has its share. What one cannot fill goes to the nearest higher appraisals, then to the nearest lower.
    private List<IGameEntry> Pick(IReadOnlyList<IGameEntry> appraised)
    {
        Queue<IGameEntry>[] pools = seedShares
            .Select(share => new Queue<IGameEntry>(appraised.Where(x => x.Appraisal == share.Appraisal).OrderBy(_ => random.NextDouble())))
            .ToArray();
        List<IGameEntry> picked = [];

        // Every share is taken before any is made up for, so that no appraisal loses its own to another.
        int[] missing = seedShares.Select((share, tier) => share.Count - Take(pools[tier], share.Count, picked)).ToArray();
        for (int tier = 0; tier < seedShares.Length; tier++)
        {
            foreach (int other in Enumerable.Range(0, tier).Reverse().Concat(Enumerable.Range(tier + 1, seedShares.Length - tier - 1)))
            {
                missing[tier] -= Take(pools[other], missing[tier], picked);
            }
        }

        return picked.OrderByDescending(x => x.Appraisal).ToList();
    }

    private int Take(Queue<IGameEntry> pool, int count, List<IGameEntry> picked)
    {
        int taken = 0;
        while (taken < count && pool.TryDequeue(out IGameEntry? entry))
        {
            picked.Add(entry);
            taken++;
        }

        return taken;
    }

    // How likely the user is to enjoy a game, going by what it is similar to and what others made of it.
    private double Score(StoreGame game, double similarity)
    {
        // Squared, so that a poorly received game falls away faster than its percentage does. No reviews say nothing.
        double reception = game.ReviewPercent is int percent ? Math.Pow(Math.Min(percent / unharmedPercent, 1), 2) : 1;
        double chance = 1 + (chanceShare * ((2 * random.NextDouble()) - 1));
        return similarity * reception * chance;
    }

    private double Weight(Appraisal appraisal)
        => appraisal switch
        {
            Appraisal.Favorite => 4,
            Appraisal.Love => 2,
            _ => 1
        };
}
