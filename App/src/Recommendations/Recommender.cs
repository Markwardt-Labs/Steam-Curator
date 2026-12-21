namespace Markwardt.SteamCurator;

/// <summary>Finds games similar to those the user appraised highest.</summary>
internal interface IRecommender
{
    /// <summary>
    /// Suggests released games from those Steam considers similar to a random set of the games appraised Like or higher, and tracked
    /// ones where there are too few of those, that pass the filters, which apply to those games and to the suggestions alike, and from games with the tags the user
    /// likes best. The suggestions the user is likeliest to enjoy come first, give or take a little chance.
    /// </summary>
    /// <param name="appraised">Every appraised game.</param>
    /// <param name="dismissed">The games dismissed without an appraisal, with the store's information where it is known.</param>
    /// <param name="tracked">The games tracked without an appraisal, with the store's information where it is known.</param>
    /// <param name="filters">What games are filtered by.</param>
    /// <param name="isExcluded">Tells which games must not be suggested.</param>
    /// <param name="country">The two letter country code the store is viewed from.</param>
    /// <param name="seeds">Which games are drawn from, or null for the default.</param>
    /// <param name="pinnedTags">Tags the user chose to like, true, or dislike, false, whatever their games say, or null for none.</param>
    /// <param name="progress">Receives what is being done.</param>
    /// <param name="cancellation">Abandons the search.</param>
    /// <returns>The suggestions.</returns>
    /// <exception cref="SteamStoreException">Nothing at all could be read from the store.</exception>
    Task<RecommendationResult> Recommend(
        IReadOnlyList<IGameEntry> appraised,
        IReadOnlyList<IGameEntry> dismissed,
        IReadOnlyList<IGameEntry> tracked,
        IRecommendationFilters filters,
        Func<uint, bool> isExcluded,
        string country,
        SeedChoice? seeds = null,
        IReadOnlyDictionary<int, bool>? pinnedTags = null,
        IProgress<string>? progress = null,
        CancellationToken cancellation = default);
}

/// <inheritdoc />
/// <param name="store">Finds similar games.</param>
/// <param name="cache">Keeps the similar games between searches.</param>
/// <param name="random">Chooses the games drawn from and unsettles the ranking.</param>
internal sealed class Recommender(ISteamStore store, ISimilarCache cache, Random random) : IRecommender
{
    // Of the next games of an appraisal to draw from, the one least like those already drawn is taken.
    private readonly int seedWindow = 6;
    private readonly int similarCount = 200;

    // The store can only narrow similar games by tag, so a type filter needs more of them to pick from.
    private readonly int similarCountNarrowed = 500;

    // Only this much of a match's worth depends on how close it is, so that the number of matches is what counts.
    private readonly double closenessShare = 0.25;

    // How far down a list of similar games closeness has halved.
    private readonly double halfClosenessPosition = 25;

    // What a game found by the tags the user likes is worth, as one of the games appraised Like is.
    private readonly double tagSourceWeight = 1;

    // The searches by the tags the user likes: how many games each asks for, and how many tags each requires.
    private readonly int tagSearches = 2;
    private readonly int tagSearchCount = 40;
    private readonly int tagsPerSearch = 2;

    // Games with a worse reception than this percentage of positive reviews lose score, the more the further below it.
    private readonly double unharmedPercent = 70;

    // How much a perfect reception raises a score, as a share of it. Games between the percentage above and a perfect one are raised in proportion.
    private readonly double receptionBonusShare = 0.6;

    // A game's percentage is first drawn toward a neutral one, as if it had this many more reviews at this percentage, so that a few
    // reviews say little and none say nothing.
    private readonly double neutralPercent = 75;
    private readonly double neutralReviews = 20;

    // The most that chance raises or lowers a score, as a share of it.
    private readonly double chanceShare = 0.1;

    // The most that being like the games the user likes raises a score, and that being more like those they dislike than like
    // those they like lowers it.
    private readonly double affinityShare = 0.5;
    private readonly double aversionShare = 0.4;

    // The most that being in every list of similar games kept lowers a score, as a share of it, and how many lists must be kept
    // before it counts.
    private readonly double commonShare = 0.4;
    private readonly int commonLists = 8;

    // Of the games listed before a game, each of the last ones that were most like the same appraised game, beyond a fair share
    // of them, lowers its score by this share, and so spreads out what a list begins with.
    private readonly double crowdingShare = 0.05;
    private readonly int crowdingMemory = 12;
    private readonly int crowdingAllowance = 2;
    private readonly int crowdingWindow = 40;
    private readonly int failureLimit = 3;

    // How many of the tags the user's games lean most toward liking and toward disliking are reported.
    private readonly int tasteTagsListed = 10;

    /// <inheritdoc />
    public async Task<RecommendationResult> Recommend(
        IReadOnlyList<IGameEntry> appraised,
        IReadOnlyList<IGameEntry> dismissed,
        IReadOnlyList<IGameEntry> tracked,
        IRecommendationFilters filters,
        Func<uint, bool> isExcluded,
        string country,
        SeedChoice? seeds = null,
        IReadOnlyDictionary<int, bool>? pinnedTags = null,
        IProgress<string>? progress = null,
        CancellationToken cancellation = default)
    {
        SeedChoice choice = seeds ?? new();
        ITagFilter tags = filters.Tags;
        ITraitFilter traits = filters.Traits;
        TasteProfile profile = new(appraised, dismissed, tracked, pinnedTags);
        bool Fits(IGameEntry game)
            => tags.Matches(game.Info?.TagIds ?? []) && traits.Matches(game.Info?.Traits ?? GameTraits.None);

        (List<IGameEntry> picked, HashSet<uint> fromTracking) = Pick(
            [.. appraised.Where(Fits)], [.. tracked.Where(x => x.Appraisal is null && x.Tracking is not null && Fits(x))], choice, profile);

        // Taken now, so that changing the filters during the search cannot mix two sets of them.
        IReadOnlyList<int> included = tags.Included;
        IReadOnlyList<int> excluded = tags.Excluded;
        GameTraits requiredTraits = traits.Included;
        GameTraits forbiddenTraits = traits.Excluded;
        NumberRange rating = filters.Rating.Value;
        NumberRange reviewCount = filters.ReviewCount.Value;
        ReleaseWindow release = filters.Release.Value;
        NumberRange price = filters.Price.Value;
        NumberRange discount = filters.Discount.Value;
        DateOnly today = DateOnly.FromDateTime(DateTime.Now);
        bool isNarrowed = requiredTraits != GameTraits.None || forbiddenTraits != GameTraits.None || !rating.IsEmpty || !reviewCount.IsEmpty || !release.IsEmpty || !price.IsEmpty || !discount.IsEmpty;
        int count = isNarrowed ? similarCountNarrowed : similarCount;
        string narrowing = included.Count + excluded.Count == 0 ? string.Empty : $"{string.Join(',', included.Order())}|{string.Join(',', excluded.Order())}";
        HashSet<uint> skipped = appraised.Concat(picked).Select(x => x.AppId).ToHashSet();
        Dictionary<uint, (StoreGame Game, List<(string? Seed, double Score)> Sources)> found = [];
        SteamStoreException? failure = null;
        int succeeded = 0;
        int failedInARow = 0;

        bool Passes(StoreGame game)
            => !skipped.Contains(game.AppId) && !isExcluded(game.AppId) && !game.IsComingSoon && included.All(game.TagIds.Contains) && !excluded.Any(game.TagIds.Contains)
                && (game.Traits & requiredTraits) == requiredTraits && (game.Traits & forbiddenTraits) == GameTraits.None
                && rating.Contains(game.ReviewPercent) && reviewCount.Contains(game.ReviewCount) && release.Contains(game, today) && price.Contains(game.Price) && discount.Contains(game.Discount);

        void Add(StoreGame game, string? seed, double weight, int position)
        {
            if (!found.TryGetValue(game.AppId, out (StoreGame Game, List<(string? Seed, double Score)> Sources) candidate))
            {
                candidate = (game, []);
                found.Add(game.AppId, candidate);
            }

            double closeness = 1 / (1 + (position / halfClosenessPosition));
            candidate.Sources.Add((seed, weight * (1 - closenessShare + (closenessShare * closeness))));
        }

        for (int i = 0; i < picked.Count && failedInARow < failureLimit; i++)
        {
            IGameEntry seed = picked[i];
            progress?.Report($"Finding games like {seed.Name} ({i + 1} of {picked.Count})...");
            IReadOnlyList<StoreGame> similar;
            try
            {
                similar = await Similar(seed.AppId, included, excluded, narrowing, count, country, cancellation);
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
            double weight = fromTracking.Contains(seed.AppId) ? Weight(seed.Tracking) : Weight(seed.Appraisal);
            for (int position = 0; position < similar.Count; position++)
            {
                // Checked here as well, because the store only excludes a tag when it is among a game's foremost ones.
                if (Passes(similar[position]))
                {
                    Add(similar[position], seed.Name, weight, position);
                }
            }
        }

        if (succeeded == 0 && failure is not null)
        {
            throw failure;
        }

        SteamStoreException? tagFailure = null;
        if (succeeded > 0)
        {
            try
            {
                await FindByTags(profile, included, excluded, requiredTraits, country, Passes, Add, progress, cancellation);
            }
            catch (SteamStoreException exception)
            {
                tagFailure = exception;
            }
        }

        SimilarFrequencies frequencies = await cache.Count(country, cancellation);
        List<(StoreGame Game, List<(string? Seed, double Score)> Sources, double Score)> scored = found.Values
            .Select(x => (x.Game, x.Sources, Score: Score(x.Game, x.Sources.Sum(source => source.Score), frequencies, profile)))
            .OrderByDescending(x => x.Score)
            .ThenBy(x => x.Game.Name, StringComparer.CurrentCultureIgnoreCase)
            .ToList();

        return new()
        {
            SeedCount = picked.Count,
            LikedTags = profile.Strongest(true, tasteTagsListed),
            DislikedTags = profile.Strongest(false, tasteTagsListed),
            Problem = (failure ?? tagFailure) is SteamStoreException problem ? $"Some similar games could not be read, so these suggestions are incomplete. {problem.Message}" : null,
            Games = Spread(scored, picked.Count)
        };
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

    // Games the store knows by the tags the user likes best, which no game similar to one they appraised may have led to.
    private async Task FindByTags(
        ITasteProfile profile,
        IReadOnlyList<int> included,
        IReadOnlyList<int> excluded,
        GameTraits requiredTraits,
        string country,
        Func<StoreGame, bool> passes,
        Action<StoreGame, string?, double, int> add,
        IProgress<string>? progress,
        CancellationToken cancellation)
    {
        List<int> favorites = profile.Favorites(tagSearches * tagsPerSearch).Where(x => !included.Contains(x) && !excluded.Contains(x)).ToList();
        for (int search = 0; search < tagSearches && (search + 1) * tagsPerSearch <= favorites.Count; search++)
        {
            progress?.Report("Finding games with the tags you like...");
            StoreSearchPage page = await store.Search(
                new StoreSearchQuery
                {
                    IncludedTags = [.. included, .. favorites.Skip(search * tagsPerSearch).Take(tagsPerSearch)],
                    ExcludedTags = excluded,
                    RequiredTraits = requiredTraits,
                    Order = StoreSearchOrder.Rating,
                    Count = tagSearchCount,
                    Country = country
                },
                cancellation);
            cancellation.ThrowIfCancellationRequested();
            if (page.AppIds.Count == 0)
            {
                continue;
            }

            IReadOnlyList<StoreGame> games = await store.GetGames(page.AppIds, country, cancellation);
            Dictionary<uint, StoreGame> byId = games.ToDictionary(x => x.AppId);
            for (int position = 0; position < page.AppIds.Count; position++)
            {
                if (byId.TryGetValue(page.AppIds[position], out StoreGame? game) && passes(game))
                {
                    add(game, null, tagSourceWeight, position);
                }
            }
        }
    }

    // The added games are always used, and the rest of the seeds are drawn. Each appraisal has its share. What one cannot fill goes to
    // the nearest higher appraisals, then to the nearest lower. What still lacks is drawn from the tracked games, those of the highest
    // priority first. Games are drawn in a random order, but of the next few, the one least like those already drawn is taken.
    private (List<IGameEntry> Picked, HashSet<uint> FromTracking) Pick(IReadOnlyList<IGameEntry> appraised, IReadOnlyList<IGameEntry> tracked, SeedChoice choice, ITasteProfile profile)
    {
        (Appraisal Appraisal, int Count)[] seedShares = [.. choice.Shares];
        List<IGameEntry> picked = [.. choice.Added.DistinctBy(x => x.AppId).Where(x => !choice.Removed.Contains(x.AppId))];
        HashSet<uint> unavailable = [.. picked.Select(x => x.AppId), .. choice.Removed];
        List<IGameEntry>[] pools = seedShares
            .Select(share => appraised.Where(x => x.Appraisal == share.Appraisal && !unavailable.Contains(x.AppId)).OrderBy(_ => random.NextDouble()).ToList())
            .ToArray();

        // Every share is taken before any is made up for, so that no appraisal loses its own to another.
        int[] missing = seedShares.Select((share, tier) => share.Count - Take(pools[tier], share.Count, picked, profile)).ToArray();
        for (int tier = 0; tier < seedShares.Length; tier++)
        {
            foreach (int other in Enumerable.Range(0, tier).Reverse().Concat(Enumerable.Range(tier + 1, seedShares.Length - tier - 1)))
            {
                missing[tier] -= Take(pools[other], missing[tier], picked, profile);
            }
        }

        HashSet<uint> fromTracking = [];
        int lacking = missing.Sum();
        foreach (Tracking level in Enum.GetValues<Tracking>().OrderDescending())
        {
            List<IGameEntry> pool = tracked.Where(x => x.Tracking == level && !unavailable.Contains(x.AppId)).OrderBy(_ => random.NextDouble()).ToList();
            int before = picked.Count;
            lacking -= Take(pool, lacking, picked, profile);
            fromTracking.UnionWith(picked.Skip(before).Select(x => x.AppId));
        }

        return (picked.OrderByDescending(x => x.Appraisal).ToList(), fromTracking);
    }

    private int Take(List<IGameEntry> pool, int count, List<IGameEntry> picked, ITasteProfile profile)
    {
        int taken = 0;
        while (taken < count && pool.Count > 0)
        {
            int chosen = 0;
            double chosenLikeness = double.MaxValue;
            for (int i = 0; i < Math.Min(seedWindow, pool.Count); i++)
            {
                IReadOnlyList<int> tags = pool[i].Info?.TagIds ?? [];
                double likeness = picked.Count == 0 ? 0 : picked.Max(x => profile.Likeness(tags, x.Info?.TagIds ?? []));
                if (likeness < chosenLikeness)
                {
                    chosen = i;
                    chosenLikeness = likeness;
                }
            }

            picked.Add(pool[chosen]);
            pool.RemoveAt(chosen);
            taken++;
        }

        return taken;
    }

    // How likely the user is to enjoy a game, going by what it is similar to, what its tags say and what others made of it.
    private double Score(StoreGame game, double similarity, SimilarFrequencies frequencies, ITasteProfile profile)
    {
        double chance = 1 + (chanceShare * ((2 * random.NextDouble()) - 1));
        double common = frequencies.Lists < commonLists ? 1 : 1 - (commonShare * Math.Min(1, frequencies.Games.GetValueOrDefault(game.AppId) / (double)frequencies.Lists));
        // What liked and disliked games share says nothing, so only being more like the disliked ones counts against a game.
        double affinity = profile.Affinity(game.TagIds);
        double taste = 1 + (affinityShare * affinity) - (aversionShare * Math.Max(0, profile.Aversion(game.TagIds) - affinity));
        return similarity * Reception(game) * common * taste * chance;
    }

    // Squared below the line, so that a poorly received game falls away faster than its percentage does, and rising in a straight line above
    // it, so that each point of approval counts the same. No reviews say nothing.
    private double Reception(StoreGame game)
    {
        if (game.ReviewPercent is not int percent)
        {
            return 1;
        }

        double estimate = ((percent * game.ReviewCount) + (neutralPercent * neutralReviews)) / (game.ReviewCount + neutralReviews);
        return estimate < unharmedPercent
            ? Math.Pow(estimate / unharmedPercent, 2)
            : 1 + (receptionBonusShare * (estimate - unharmedPercent) / (100 - unharmedPercent));
    }

    // Puts the best first, but lets a game wait a little when the games just before it were most like the same appraised game.
    private List<Recommendation> Spread(List<(StoreGame Game, List<(string? Seed, double Score)> Sources, double Score)> scored, int seedCount)
    {
        int allowed = Math.Max(crowdingAllowance, crowdingMemory / Math.Max(1, seedCount));
        List<Recommendation> ranked = [];
        Queue<string?> recent = new();
        List<(StoreGame Game, List<(string? Seed, double Score)> Sources, double Score)> waiting = [.. scored];
        while (waiting.Count > 0)
        {
            int chosen = 0;
            double chosenScore = double.MinValue;
            for (int i = 0; i < Math.Min(crowdingWindow, waiting.Count); i++)
            {
                string? lead = Lead(waiting[i].Sources);
                double score = waiting[i].Score * Math.Pow(1 - crowdingShare, Math.Max(0, recent.Count(x => x == lead) - allowed));
                if (score > chosenScore)
                {
                    chosen = i;
                    chosenScore = score;
                }
            }

            (StoreGame game, List<(string? Seed, double Score)> sources, _) = waiting[chosen];
            waiting.RemoveAt(chosen);
            recent.Enqueue(Lead(sources));
            if (recent.Count > crowdingMemory)
            {
                recent.Dequeue();
            }

            ranked.Add(new()
            {
                Game = game,
                SimilarTo = sources.Where(x => x.Seed is not null).OrderByDescending(x => x.Score).Select(x => x.Seed!).ToList(),
                IsFromTags = sources.Any(x => x.Seed is null)
            });
        }

        return ranked;
    }

    private string? Lead(List<(string? Seed, double Score)> sources)
        => sources.OrderByDescending(x => x.Score).First().Seed;

    // A priority weighs as a Love does, a tracked game as a Like and a backburner game a quarter of that.
    private double Weight(Tracking? tracking)
        => tracking switch
        {
            Tracking.Priority => 2,
            Tracking.Tracked => 1,
            _ => 0.25
        };

    private double Weight(Appraisal? appraisal)
        => appraisal switch
        {
            Appraisal.Favorite => 4,
            Appraisal.Love => 2,
            _ => 1
        };
}
