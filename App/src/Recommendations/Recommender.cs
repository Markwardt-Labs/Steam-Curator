namespace Markwardt.SteamCurator;

/// <summary>Finds games like those the user added, and like those they appraised highest.</summary>
internal interface IRecommender
{
    /// <summary>
    /// Draws the games of each seed group and suggests, for each, released games from those Steam considers similar to them, and
    /// from those with their most telling tags, that pass the group's filters. The suggestions the user is likeliest to enjoy
    /// come first, give or take a little chance.
    /// </summary>
    /// <param name="appraised">Every appraised game.</param>
    /// <param name="dismissed">The games avoided or expelled without an appraisal, with the store's information where it is known.</param>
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

    /// <summary>
    /// Looks further for each group, among the games similar to those found to match it best, which reaches games that its own
    /// games are not listed with.
    /// </summary>
    /// <param name="result">The suggestions so far.</param>
    /// <param name="matches">The games that match each group best, group by group.</param>
    /// <param name="isExcluded">Tells which games must not be suggested.</param>
    /// <param name="country">The two letter country code the store is viewed from.</param>
    /// <param name="cancellation">Abandons the search.</param>
    /// <returns>The games each group had not found before, the likeliest first. What cannot be read is left out.</returns>
    Task<IReadOnlyList<IReadOnlyList<Recommendation>>> Widen(
        RecommendationResult result,
        IReadOnlyList<IReadOnlyList<uint>> matches,
        Func<uint, bool> isExcluded,
        string country,
        CancellationToken cancellation = default);
}

/// <inheritdoc />
/// <param name="store">Finds similar games.</param>
/// <param name="cache">Keeps the similar games between searches.</param>
/// <param name="random">Chooses the games drawn from and unsettles the ranking.</param>
/// <param name="weights">How much store tags count.</param>
internal sealed class Recommender(ISteamStore store, ISimilarCache cache, Random random, TagWeights weights) : IRecommender
{
    private readonly int similarCount = 200;

    // The store can only narrow similar games by tag, so a type filter needs more of them to pick from.
    private readonly int similarCountNarrowed = 500;

    // Only this much of a match's worth depends on how close it is, so that the number of matches is what counts.
    private readonly double closenessShare = 0.25;

    // How far down a list of similar games closeness has halved.
    private readonly double halfClosenessPosition = 25;

    /// <summary>Initializes a new instance of the <see cref="Recommender"/> class with the weights found best.</summary>
    /// <param name="store">Finds similar games.</param>
    /// <param name="cache">Keeps the similar games between searches.</param>
    /// <param name="random">Chooses the games drawn from and unsettles the ranking.</param>
    public Recommender(ISteamStore store, ISimilarCache cache, Random random)
        : this(store, cache, random, new TagWeights())
    {
    }

    private readonly SeedDrawer drawer = new(random);
    private readonly ReviewReception reception = new();
    private readonly TagLikeness likeness = new();
    private readonly DistinctiveTags distinctive = new();
    private readonly LessLikeness lessLikeness = new();

    // The search by tags: how many of the seeds' tags are searched for, two at a time, how many games each search asks for and
    // what a game found by one is worth, as one of the games appraised Like would give it.
    private readonly int searchedTags = 3;
    private readonly int searchCount = 50;
    private readonly double searchWeight = 1;

    // How many of a game's foremost tags say what it is, when telling what to be less like.
    private readonly int lessTags = 10;

    // What a game for adults only keeps of its score where no seed is one.
    private readonly double adultShare = 0.3;

    // The most that chance raises or lowers a score, as a share of it.
    private readonly double chanceShare = 0.1;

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
        List<IGameEntry> picked = plan.Groups.SelectMany(x => x.Added.Concat(x.Rejected)).ToList();
        uint[] unknown = picked.Where(x => x.Info is null).Select(x => x.AppId).Distinct().ToArray();
        if (unknown.Length > 0)
        {
            try
            {
                Dictionary<uint, StoreGame> read = (await store.GetGames(unknown, country, cancellation)).DistinctBy(x => x.AppId).ToDictionary(x => x.AppId);
                foreach (IGameEntry entry in picked.Where(x => x.Info is null))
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
        HashSet<uint> skipped = appraised.Concat(seeds.SelectMany(x => x)).Concat(plan.Groups.SelectMany(x => x.Rejected)).Select(x => x.AppId).ToHashSet();
        List<IReadOnlyList<int>> allTags = appraised.Concat(dismissed).Concat(tracked).Select(x => x.Info?.TagIds ?? []).Where(x => x.Count > 0).ToList();
        DateOnly today = DateOnly.FromDateTime(DateTime.Now);
        List<Dictionary<uint, (StoreGame Game, List<(IGameEntry? Seed, double Score)> Sources)>> found = [];
        int succeeded = 0;
        int failedInARow = 0;

        for (int group = 0; group < plan.Groups.Count; group++)
        {
            found.Add([]);
            GameFilter filter = plan.Groups[group].Filter;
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
                    similar = await Similar(seed.AppId, filter, country, cancellation);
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

                    if (!found[group].TryGetValue(game.AppId, out (StoreGame Game, List<(IGameEntry? Seed, double Score)> Sources) candidate))
                    {
                        candidate = (game, []);
                        found[group].Add(game.AppId, candidate);
                    }

                    candidate.Sources.Add((seed, Weight(seed.Appraisal) * Closeness(position)));
                }
            }

            // The store's similar games are often the well known ones, so its games with the seeds' most telling tags are looked
            // through as well.
            List<int> telling = distinctive.Pick(Measured(plan.Groups[group], seeds[group]).Select(x => x.Info?.TagIds ?? []).ToList(), allTags, searchedTags)
                .Where(x => !filter.ExcludedTags.Contains(x))
                .ToList();
            // Asked for together, as each takes two requests of the store.
            List<Task<IReadOnlyList<StoreGame>>> searches = failedInARow < failureLimit
                ? Pairs(telling).Select(x => Tagged(x, filter, country, cancellation)).ToList()
                : [];
            foreach (Task<IReadOnlyList<StoreGame>> search in searches)
            {
                IReadOnlyList<StoreGame> tagged;
                try
                {
                    tagged = await search;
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
                for (int position = 0; position < tagged.Count; position++)
                {
                    // One already found as similar is not counted again for having the tags.
                    StoreGame game = tagged[position];
                    if (skipped.Contains(game.AppId) || isExcluded(game.AppId) || game.IsComingSoon || !filter.Passes(game, today) || found[group].ContainsKey(game.AppId))
                    {
                        continue;
                    }

                    found[group].Add(game.AppId, (game, [(null, searchWeight * Closeness(position))]));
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
                Games = Rank([.. found[group].Values], plan.Groups[group], seeds[group], tree, frequencies, profile),
                Seeds = seeds[group].Select(x => x.AppId).ToList(),
                Added = seeds[group].Select(x => x.AppId).Where(added.Contains).ToList(),
                SeedTags = seeds[group].Select(x => x.Info?.TagIds ?? []).ToList(),
                SeedTraits = seeds[group].Select(x => x.Info?.Traits ?? GameTraits.None).ToList(),
                Favored = plan.Groups[group].Favored,
                Rejected = plan.Groups[group].Rejected.Select(x => new RejectedGame(x.AppId, x.Info?.TagIds ?? [])).ToList(),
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

    /// <inheritdoc />
    public async Task<IReadOnlyList<IReadOnlyList<Recommendation>>> Widen(
        RecommendationResult result,
        IReadOnlyList<IReadOnlyList<uint>> matches,
        Func<uint, bool> isExcluded,
        string country,
        CancellationToken cancellation = default)
    {
        HashSet<uint> skipped = [.. result.Appraisals.Keys, .. result.Seeds, .. result.Groups.SelectMany(x => x.Rejected).Select(x => x.AppId)];
        DateOnly today = DateOnly.FromDateTime(DateTime.Now);
        List<IReadOnlyList<Recommendation>> widened = [];
        int failedInARow = 0;
        for (int group = 0; group < result.Groups.Count; group++)
        {
            GroupResult found = result.Groups[group];
            HashSet<uint> listed = [.. found.Games.Select(x => x.Game.AppId)];
            Dictionary<uint, (StoreGame Game, double Score)> more = [];
            foreach (uint match in group < matches.Count ? matches[group] : [])
            {
                if (failedInARow >= failureLimit)
                {
                    break;
                }

                IReadOnlyList<StoreGame> similar;
                try
                {
                    similar = await Similar(match, found.Filter, country, cancellation);
                }
                catch (SteamStoreException)
                {
                    failedInARow++;
                    continue;
                }

                cancellation.ThrowIfCancellationRequested();
                failedInARow = 0;
                for (int position = 0; position < similar.Count; position++)
                {
                    StoreGame game = similar[position];
                    if (skipped.Contains(game.AppId) || listed.Contains(game.AppId) || isExcluded(game.AppId) || game.IsComingSoon || !found.Filter.Passes(game, today))
                    {
                        continue;
                    }

                    (StoreGame Game, double Score) candidate = more.GetValueOrDefault(game.AppId, (game, 0));
                    more[game.AppId] = (candidate.Game, candidate.Score + (searchWeight * Closeness(position)));
                }
            }

            widened.Add(Order([.. more.Values], found));
        }

        return widened;
    }

    // Ordered as far as can be told before they are described, which settles which of them are.
    private List<Recommendation> Order(List<(StoreGame Game, double Score)> candidates, GroupResult group)
    {
        bool isAdultWelcome = group.Filter.IncludedTraits.HasFlag(GameTraits.Adult) || group.SeedTraits.Any(x => x.HasFlag(GameTraits.Adult));
        IReadOnlyList<double> alike = likeness.Measure(candidates.Select(x => x.Game.TagIds).ToList(), group.SeedTags);
        return candidates
            .Select((x, index) => new Recommendation
            {
                Game = x.Game,
                Score = x.Score * reception.Factor(x.Game) * Likened(alike[index]) * (x.Game.Traits.HasFlag(GameTraits.Adult) && !isAdultWelcome ? adultShare : 1),
                Merit = x.Score,
                SimilarTo = [],
                IsFromMatches = true
            })
            .OrderByDescending(x => x.Score)
            .ThenBy(x => x.Game.Name, StringComparer.CurrentCultureIgnoreCase)
            .ToList();
    }

    // What being this much like the seeds by tags does to a score.
    private double Likened(double alike)
        => Math.Pow(weights.LikenessFloor + alike, weights.LikenessPower);

    // The games the user added say what a group is after, and with none added those drawn do.
    private IReadOnlyList<IGameEntry> Measured(GroupPlan group, IReadOnlyList<IGameEntry> seeds)
    {
        HashSet<uint> added = group.Added.Select(x => x.AppId).ToHashSet();
        List<IGameEntry> own = seeds.Where(x => added.Contains(x.AppId)).ToList();
        return own.Count > 0 ? own : seeds;
    }

    // Of three tags, each pair: games with any two of them have much of what the seeds are.
    private IEnumerable<IReadOnlyList<int>> Pairs(List<int> tags)
        => tags.Count < 2
            ? tags.Select(x => (IReadOnlyList<int>)[x])
            : tags.SelectMany((first, i) => tags.Skip(i + 1).Select(second => (IReadOnlyList<int>)[first, second]));

    // How much of a match's worth is left to a game this far down a list.
    private double Closeness(int position)
        => 1 - closenessShare + (closenessShare / (1 + (position / halfClosenessPosition)));

    private Dictionary<int, double> Foremost(IReadOnlyList<int> tags)
        => tags.Take(lessTags).Distinct().ToDictionary(x => x, _ => 1.0);

    // What a game keeps of its score for being like what the group is to be less like.
    private Func<StoreGame, double> Unwanted(GroupPlan group, IReadOnlyList<IGameEntry> measured, List<StoreGame> candidates, DescriptorTree tree)
    {
        Dictionary<int, double> rarity = candidates.SelectMany(x => x.TagIds.Take(lessTags).Distinct())
            .CountBy(x => x)
            .ToDictionary(x => x.Key, x => Math.Log((candidates.Count + 1.0) / (x.Value + 1.0)));
        Func<IReadOnlyDictionary<int, double>, double> less = lessLikeness.Against(
            group.Rejected.Select(x => Foremost(x.Info?.TagIds ?? [])).ToList<IReadOnlyDictionary<int, double>>(),
            measured.Select(x => Foremost(x.Info?.TagIds ?? [])).ToList<IReadOnlyDictionary<int, double>>(),
            rarity);
        bool isAdultWelcome = group.Filter.IncludedTraits.HasFlag(GameTraits.Adult)
            || measured.Any(x => x.Info?.Traits.HasFlag(GameTraits.Adult) == true)
            || tree.Descriptors.Any(x => x.IsSexual && group.Favored.Contains(x.Id));
        return game => less(Foremost(game.TagIds)) * (game.Traits.HasFlag(GameTraits.Adult) && !isAdultWelcome ? adultShare : 1);
    }

    private List<Recommendation> Rank(
        List<(StoreGame Game, List<(IGameEntry? Seed, double Score)> Sources)> candidates,
        GroupPlan group,
        IReadOnlyList<IGameEntry> seeds,
        DescriptorTree tree,
        SimilarFrequencies frequencies,
        ITasteProfile profile)
    {
        HashSet<uint> added = group.Added.Select(x => x.AppId).ToHashSet();
        Func<StoreGame, double> unwanted = Unwanted(group, Measured(group, seeds), candidates.Select(x => x.Game).ToList(), tree);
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
                double taste = 1 + (weights.AffinityShare * affinity) - (weights.AversionShare * aversion);
                Recommendation recommendation = new()
                {
                    Game = x.Game,
                    Score = similarity * reception.Factor(x.Game) * taste * unwanted(x.Game) * Likened(alike[index]),
                    Merit = similarity * (1 + (meritTasteShare * Math.Clamp(affinity - aversion, -1, 1))),
                    SimilarTo = x.Sources.Where(source => source.Seed is not null && added.Contains(source.Seed.AppId))
                        .OrderByDescending(source => source.Score)
                        .Select(source => source.Seed!.Name)
                        .ToList(),
                    IsFromSearch = x.Sources.All(source => source.Seed is null)
                };

                // Zero stands for the search by tags, which leads what no seed listed.
                return (recommendation, x.Sources.OrderByDescending(source => source.Score).First().Seed?.AppId ?? 0);
            })
            .OrderByDescending(x => x.recommendation.Score)
            .ThenBy(x => x.recommendation.Game.Name, StringComparer.CurrentCultureIgnoreCase)
            .ToList();
        return Spread(scored, seeds.Count);
    }

    // From the cache if it has them, which saves asking, and otherwise from the store.
    private async Task<IReadOnlyList<StoreGame>> Similar(uint appId, GameFilter filter, string country, CancellationToken cancellation = default)
    {
        IReadOnlyList<int> included = filter.IncludedTags;
        IReadOnlyList<int> excluded = filter.ExcludedTags;
        int count = filter.IsNarrowed ? similarCountNarrowed : similarCount;
        string narrowing = included.Count + excluded.Count == 0 ? string.Empty : $"{string.Join(',', included.Order())}|{string.Join(',', excluded.Order())}";
        IReadOnlyList<StoreGame>? kept = await cache.Load(appId, country, count, narrowing, cancellation);
        if (kept is not null)
        {
            return kept;
        }

        IReadOnlyList<StoreGame> similar = await store.GetSimilar(appId, included, excluded, count, country, cancellation);
        await cache.Save(appId, country, count, narrowing, similar, cancellation);
        return similar;
    }

    // Games with all of some tags, from the cache if it has them. Kept with the similar games, under no game.
    private async Task<IReadOnlyList<StoreGame>> Tagged(IReadOnlyList<int> tags, GameFilter filter, string country, CancellationToken cancellation = default)
    {
        List<int> included = filter.IncludedTags.Concat(tags).Distinct().Order().ToList();
        string narrowing = string.Create(
            CultureInfo.InvariantCulture,
            $"search|{string.Join(',', included)}|{string.Join(',', filter.ExcludedTags.Order())}|{(int)filter.IncludedTraits}");
        if (await cache.Load(0, country, searchCount, narrowing, cancellation) is IReadOnlyList<StoreGame> kept)
        {
            return kept;
        }

        StoreSearchPage page = await store.Search(
            new StoreSearchQuery
            {
                IncludedTags = included,
                ExcludedTags = filter.ExcludedTags,
                RequiredTraits = filter.IncludedTraits,
                Order = StoreSearchOrder.Rating,
                Country = country,
                Count = searchCount
            },
            cancellation);
        Dictionary<uint, StoreGame> read = page.AppIds.Count == 0
            ? []
            : (await store.GetGames(page.AppIds, country, cancellation)).DistinctBy(x => x.AppId).ToDictionary(x => x.AppId);
        List<StoreGame> games = page.AppIds.Where(read.ContainsKey).Select(x => read[x]).ToList();
        await cache.Save(0, country, searchCount, narrowing, games, cancellation);
        return games;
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
