namespace Markwardt.SteamCurator;

/// <summary>Finds games similar to those the user appraised highest.</summary>
internal interface IRecommender
{
    /// <summary>
    /// Suggests games from those Steam considers similar to the highest appraised games that pass the filters. The tags,
    /// traits and name apply to those games and to the suggestions alike. The appraisal filter can only apply to those
    /// games, as the custom tag filter does, and the rating, release date and price filters apply to the suggestions. The
    /// ownership filter, and the excluded custom tags, are the caller's to apply to the suggestions, through
    /// <paramref name="isExcluded"/>.
    /// </summary>
    /// <param name="appraised">Every appraised game.</param>
    /// <param name="filters">What games are filtered by.</param>
    /// <param name="name">Text that game names must contain.</param>
    /// <param name="isExcluded">Tells which games must not be suggested.</param>
    /// <param name="country">The two letter country code the store is viewed from.</param>
    /// <param name="progress">Receives what is being done.</param>
    /// <param name="cancellation">Abandons the search.</param>
    /// <returns>The suggestions.</returns>
    /// <exception cref="SteamStoreException">Nothing at all could be read from the store.</exception>
    Task<RecommendationResult> Recommend(
        IReadOnlyList<IGameEntry> appraised,
        IFilterChoices filters,
        string name,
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

    // The store can only narrow similar games by tag and release, so other filters need more of them to pick from.
    private readonly int similarCountNarrowed = 500;

    // How far down a list of similar games a match is worth half as much as the first.
    private readonly double halfWorthPosition = 25;
    private readonly int failureLimit = 3;

    /// <inheritdoc />
    public async Task<RecommendationResult> Recommend(
        IReadOnlyList<IGameEntry> appraised,
        IFilterChoices filters,
        string name,
        Func<uint, bool> isExcluded,
        string country,
        IProgress<string>? progress = null,
        CancellationToken cancellation = default)
    {
        ITagFilter tags = filters.Tags;
        ITraitFilter traits = filters.Traits;
        bool Matches(string gameName, StoreGame? game)
            => gameName.Contains(name, StringComparison.CurrentCultureIgnoreCase) && tags.Matches(game?.TagIds ?? [])
                && traits.Matches(game?.Traits ?? GameTraits.None);

        List<IGameEntry> seeds = appraised
            .Where(x => x.Appraisal >= Appraisal.Like && filters.Appraisals.Value.Contains(x.Appraisal) && filters.CustomTags.Matches(x.CustomTags)
                && Matches(x.Name, x.Info))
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
        NumberRange rating = filters.Rating.Value;
        ReleaseWindow release = filters.Release.Value;
        NumberRange price = filters.Price.Value;
        DateOnly today = DateOnly.FromDateTime(DateTime.Now);
        bool isNarrowed = name.Length > 0 || filters.Ownership.ChosenCount > 0 || filters.CustomTags.Excluded.Count > 0 || requiredTraits != GameTraits.None || forbiddenTraits != GameTraits.None
            || !rating.IsEmpty || !release.IsEmpty || !price.IsEmpty;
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
                similar = await store.GetSimilar(seed.AppId, included, excluded, release.Period == ReleasePeriod.Upcoming, isNarrowed ? similarCountNarrowed : similarCount, country, cancellation);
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
                if (skipped.Contains(game.AppId) || isExcluded(game.AppId) || !(game.Name.Contains(name, StringComparison.CurrentCultureIgnoreCase)
                    && included.All(game.TagIds.Contains) && !excluded.Any(game.TagIds.Contains)
                    && (game.Traits & requiredTraits) == requiredTraits && (game.Traits & forbiddenTraits) == GameTraits.None
                    && rating.Contains(game.ReviewPercent) && release.Contains(game, today) && price.Contains(game.Price)))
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
