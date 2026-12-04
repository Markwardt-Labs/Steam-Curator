namespace Markwardt.SteamCurator;

/// <summary>Finds games similar to those the user appraised highest.</summary>
internal interface IRecommender
{
    /// <summary>
    /// Suggests released games from those Steam considers similar to the highest appraised games that pass the filters,
    /// which apply to those games and to the suggestions alike.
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
internal sealed class Recommender(ISteamStore store) : IRecommender
{
    private readonly int seedLimit = 12;
    private readonly int similarCount = 200;

    // The store can only narrow similar games by tag, so a type filter needs more of them to pick from.
    private readonly int similarCountNarrowed = 500;

    // How far down a list of similar games a match is worth half as much as the first.
    private readonly double halfWorthPosition = 25;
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
        List<IGameEntry> seeds = appraised
            .Where(x => x.Appraisal >= Appraisal.Like && tags.Matches(x.Info?.TagIds ?? []) && traits.Matches(x.Info?.Traits ?? GameTraits.None))
            .OrderByDescending(x => x.Appraisal)
            .ThenByDescending(x => x.Owned?.Playtime ?? TimeSpan.Zero)
            .ThenBy(x => x.Name, StringComparer.CurrentCultureIgnoreCase)
            .Take(seedLimit)
            .ToList();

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

                candidate.Sources.Add((seed.Name, weight / (1 + (position / halfWorthPosition))));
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
                .OrderByDescending(x => x.Sources.Sum(source => source.Score))
                .ThenByDescending(x => x.Game.RatingScore)
                .ThenBy(x => x.Game.Name, StringComparer.CurrentCultureIgnoreCase)
                .Select(x => new Recommendation { Game = x.Game, SimilarTo = x.Sources.OrderByDescending(source => source.Score).Select(source => source.Seed).ToList() })
                .ToList()
        };
    }

    private double Weight(Appraisal appraisal)
        => appraisal switch
        {
            Appraisal.Favorite => 4,
            Appraisal.Love => 2,
            _ => 1
        };
}
