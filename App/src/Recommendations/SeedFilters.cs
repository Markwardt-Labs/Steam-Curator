namespace Markwardt.SteamCurator;

/// <summary>What a seed keeps of a set of recommendation filters.</summary>
internal sealed record SeedFilters
{
    /// <summary>Gets the store tags a game must have.</summary>
    public IReadOnlyList<StoreTag> IncludedTags { get; init; } = [];

    /// <summary>Gets the store tags a game must not have.</summary>
    public IReadOnlyList<StoreTag> ExcludedTags { get; init; } = [];

    /// <summary>Gets the descriptors a game must have.</summary>
    public IReadOnlyList<StoreTag> IncludedDescriptors { get; init; } = [];

    /// <summary>Gets the descriptors a game must not have.</summary>
    public IReadOnlyList<StoreTag> ExcludedDescriptors { get; init; } = [];

    /// <summary>Gets the traits a game must have.</summary>
    public GameTraits IncludedTraits { get; init; }

    /// <summary>Gets the traits a game must not have.</summary>
    public GameTraits ExcludedTraits { get; init; }

    /// <summary>Gets the share of positive reviews filtered by.</summary>
    public NumberRange Rating { get; init; } = new();

    /// <summary>Gets the number of reviews filtered by.</summary>
    public NumberRange ReviewCount { get; init; } = new();

    /// <summary>Gets the release window filtered by.</summary>
    public ReleaseWindow Release { get; init; } = new();

    /// <summary>Gets the price filtered by.</summary>
    public NumberRange Price { get; init; } = new();

    /// <summary>Gets the discount filtered by.</summary>
    public NumberRange Discount { get; init; } = new();

    /// <summary>Gets whether nothing is missing, as something could be of saved data that is damaged.</summary>
    public bool IsWhole => this is { IncludedTags: not null, ExcludedTags: not null, IncludedDescriptors: not null, ExcludedDescriptors: not null, Rating: not null, ReviewCount: not null, Release: not null, Price: not null, Discount: not null }
        && IncludedTags.Concat(ExcludedTags).Concat(IncludedDescriptors).Concat(ExcludedDescriptors).All(x => x is { Name: not null });

    /// <summary>Takes what a set of filters has chosen.</summary>
    /// <param name="filters">The filters.</param>
    /// <returns>What they have.</returns>
    public static SeedFilters From(IRecommendationFilters filters)
    {
        List<StoreTag> Named(ITagFilter filter, IReadOnlyList<int> ids)
            => ids.Select(x => new StoreTag { Id = x, Name = filter.Name(x)! }).ToList();

        return new()
        {
            IncludedTags = Named(filters.Tags, filters.Tags.Included),
            ExcludedTags = Named(filters.Tags, filters.Tags.Excluded),
            IncludedDescriptors = Named(filters.Descriptors, filters.Descriptors.Included),
            ExcludedDescriptors = Named(filters.Descriptors, filters.Descriptors.Excluded),
            IncludedTraits = filters.Traits.Included,
            ExcludedTraits = filters.Traits.Excluded,
            Rating = filters.Rating.Value,
            ReviewCount = filters.ReviewCount.Value,
            Release = filters.Release.Value,
            Price = filters.Price.Value,
            Discount = filters.Discount.Value
        };
    }

    /// <summary>Chooses these in a set of filters, in place of what it has, without it raising a change.</summary>
    /// <param name="filters">The filters.</param>
    public void ApplyTo(IRecommendationFilters filters)
    {
        filters.Reset();
        filters.Tags.Choose(IncludedTags, ExcludedTags);
        filters.Descriptors.Choose(IncludedDescriptors, ExcludedDescriptors);
        filters.Traits.Choose(IncludedTraits, ExcludedTraits);
        filters.Rating.Choose(Rating);
        filters.ReviewCount.Choose(ReviewCount);
        filters.Release.Choose(Release);
        filters.Price.Choose(Price);
        filters.Discount.Choose(Discount);
    }

    /// <summary>Puts what is chosen in one order and leaves out names, which the store may change, so that sets can be compared.</summary>
    /// <returns>The same choices.</returns>
    public SeedFilters Normalize()
    {
        List<StoreTag> Sorted(IReadOnlyList<StoreTag> tags)
            => tags.Select(x => new StoreTag { Id = x.Id, Name = string.Empty }).OrderBy(x => x.Id).ToList();

        return this with
        {
            IncludedTags = Sorted(IncludedTags),
            ExcludedTags = Sorted(ExcludedTags),
            IncludedDescriptors = Sorted(IncludedDescriptors),
            ExcludedDescriptors = Sorted(ExcludedDescriptors)
        };
    }
}
