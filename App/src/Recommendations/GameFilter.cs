namespace Markwardt.SteamCurator;

/// <summary>Filters as they were when a search began, so that changing them during it cannot mix two sets. Every set must be passed.</summary>
internal sealed record GameFilter
{
    /// <summary>Gets the store tags a game must have.</summary>
    public IReadOnlyList<int> IncludedTags { get; init; } = [];

    /// <summary>Gets the store tags a game must not have.</summary>
    public IReadOnlyList<int> ExcludedTags { get; init; } = [];

    /// <summary>Gets the traits a game must have.</summary>
    public GameTraits IncludedTraits { get; init; }

    /// <summary>Gets the traits a game must not have.</summary>
    public GameTraits ExcludedTraits { get; init; }

    /// <summary>Gets the ranges the share of positive reviews must be in.</summary>
    public IReadOnlyList<NumberRange> Ratings { get; init; } = [];

    /// <summary>Gets the ranges the number of reviews must be in.</summary>
    public IReadOnlyList<NumberRange> ReviewCounts { get; init; } = [];

    /// <summary>Gets the windows the release must be in.</summary>
    public IReadOnlyList<ReleaseWindow> Releases { get; init; } = [];

    /// <summary>Gets the ranges the price must be in.</summary>
    public IReadOnlyList<NumberRange> Prices { get; init; } = [];

    /// <summary>Gets the ranges the discount must be in.</summary>
    public IReadOnlyList<NumberRange> Discounts { get; init; } = [];

    /// <summary>Gets the descriptors a game must have.</summary>
    public IReadOnlyList<int> IncludedDescriptors { get; init; } = [];

    /// <summary>Gets the descriptors a game must not have.</summary>
    public IReadOnlyList<int> ExcludedDescriptors { get; init; } = [];

    /// <summary>Gets whether anything is filtered by that the store cannot narrow similar games by.</summary>
    public bool IsNarrowed => IncludedTraits != GameTraits.None || ExcludedTraits != GameTraits.None
        || Ratings.Count + ReviewCounts.Count + Releases.Count + Prices.Count + Discounts.Count > 0;

    /// <summary>Takes a copy of sets of filters as they are now.</summary>
    /// <param name="filters">The sets.</param>
    /// <returns>The copy.</returns>
    public static GameFilter From(params IRecommendationFilters[] filters)
    {
        List<NumberRange> Ranges(Func<IRecommendationFilters, NumberRange> chosen)
            => filters.Select(chosen).Where(x => !x.IsEmpty).ToList();

        return new()
        {
            IncludedTags = filters.SelectMany(x => x.Tags.Included).Distinct().ToList(),
            ExcludedTags = filters.SelectMany(x => x.Tags.Excluded).Distinct().ToList(),
            IncludedTraits = filters.Aggregate(GameTraits.None, (traits, x) => traits | x.Traits.Included),
            ExcludedTraits = filters.Aggregate(GameTraits.None, (traits, x) => traits | x.Traits.Excluded),
            Ratings = Ranges(x => x.Rating.Value),
            ReviewCounts = Ranges(x => x.ReviewCount.Value),
            Releases = filters.Select(x => x.Release.Value).Where(x => !x.IsEmpty).ToList(),
            Prices = Ranges(x => x.Price.Value),
            Discounts = Ranges(x => x.Discount.Value),
            IncludedDescriptors = filters.SelectMany(x => x.Descriptors.Included).Distinct().ToList(),
            ExcludedDescriptors = filters.SelectMany(x => x.Descriptors.Excluded).Distinct().ToList()
        };
    }

    /// <summary>Tells whether a game's tags and traits pass, which decide what may be drawn as well as what is suggested.</summary>
    /// <param name="tagIds">Its store tags.</param>
    /// <param name="traits">Its traits.</param>
    /// <returns>Whether they pass.</returns>
    public bool MatchesType(IReadOnlyList<int> tagIds, GameTraits traits)
        => IncludedTags.All(tagIds.Contains) && !ExcludedTags.Any(tagIds.Contains)
            && (traits & IncludedTraits) == IncludedTraits && (traits & ExcludedTraits) == GameTraits.None;

    /// <summary>Tells whether a game passes everything the store says of it.</summary>
    /// <param name="game">The game.</param>
    /// <param name="today">The day release windows are reckoned from.</param>
    /// <returns>Whether it may be suggested, as far as these go.</returns>
    public bool Passes(StoreGame game, DateOnly today)
        => MatchesType(game.TagIds, game.Traits) && Ratings.All(x => x.Contains(game.ReviewPercent)) && ReviewCounts.All(x => x.Contains(game.ReviewCount))
            && Releases.All(x => x.Contains(game, today)) && Prices.All(x => x.Contains(game.Price)) && Discounts.All(x => x.Contains(game.Discount));

    /// <summary>Tells whether the descriptors a game has pass.</summary>
    /// <param name="present">The descriptors it has.</param>
    /// <returns>Whether they pass.</returns>
    public bool MatchesDescriptors(IReadOnlyList<int> present)
        => IncludedDescriptors.All(present.Contains) && !ExcludedDescriptors.Any(present.Contains);
}
