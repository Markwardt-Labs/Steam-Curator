namespace Markwardt.SteamCurator;

/// <summary>A choice of every filter but the name, of the order and of how games are shown, as a view keeps it.</summary>
internal sealed record FilterSet
{
    /// <summary>Gets whether cards give details, rather than being posters. Views saved without it give them.</summary>
    public bool IsDetailed { get; init; } = true;

    /// <summary>Gets what games are ordered by.</summary>
    public GameSort Sort { get; init; }

    /// <summary>Gets what games must belong to the account by at least one of.</summary>
    public GameOwnership IncludedOwnership { get; init; }

    /// <summary>Gets what games must not belong to the account by.</summary>
    public GameOwnership ExcludedOwnership { get; init; }

    /// <summary>Gets the tags games must all have. Their names are kept to show them before the store has been read.</summary>
    public IReadOnlyList<StoreTag> IncludedTags { get; init; } = [];

    /// <summary>Gets the tags games must not have any of.</summary>
    public IReadOnlyList<StoreTag> ExcludedTags { get; init; } = [];

    /// <summary>Gets the descriptors games must all have.</summary>
    public IReadOnlyList<StoreTag> IncludedDescriptors { get; init; } = [];

    /// <summary>Gets the descriptors games must not have any of.</summary>
    public IReadOnlyList<StoreTag> ExcludedDescriptors { get; init; } = [];

    /// <summary>Gets the ids of the custom tags games must all have.</summary>
    public IReadOnlyList<int> IncludedCustomTags { get; init; } = [];

    /// <summary>Gets the ids of the custom tags games must not have any of.</summary>
    public IReadOnlyList<int> ExcludedCustomTags { get; init; } = [];

    /// <summary>Gets the traits games must all have.</summary>
    public GameTraits IncludedTraits { get; init; }

    /// <summary>Gets the traits games must not have any of.</summary>
    public GameTraits ExcludedTraits { get; init; }

    /// <summary>Gets the appraisals games may have.</summary>
    public AppraisalRange Appraisals { get; init; } = new();

    /// <summary>Gets the percentage of positive reviews games may have.</summary>
    public NumberRange Rating { get; init; } = new();

    /// <summary>Gets the number of reviews games may have.</summary>
    public NumberRange ReviewCount { get; init; } = new();

    /// <summary>Gets when games may have been released.</summary>
    public ReleaseWindow Release { get; init; } = new();

    /// <summary>Gets the price games may have.</summary>
    public NumberRange Price { get; init; } = new();

    /// <summary>Gets the percentage off games may be on sale at.</summary>
    public NumberRange Discount { get; init; } = new();

    /// <summary>Gets whether nothing is filtered or ordered by.</summary>
    public bool IsEmpty => Sort == GameSort.Default && IncludedOwnership == GameOwnership.None && ExcludedOwnership == GameOwnership.None && IncludedTags.Count == 0 && ExcludedTags.Count == 0
        && IncludedDescriptors.Count == 0 && ExcludedDescriptors.Count == 0 && IncludedCustomTags.Count == 0 && ExcludedCustomTags.Count == 0 && IncludedTraits == GameTraits.None && ExcludedTraits == GameTraits.None
        && Appraisals.IsEmpty && Rating.IsEmpty && ReviewCount.IsEmpty && Release.IsEmpty && Price.IsEmpty && Discount.IsEmpty;

    /// <summary>Gets whether nothing is missing, as JSON can put a null wherever the types say there is none.</summary>
    public bool IsWhole => this is { IncludedTags: not null, ExcludedTags: not null, IncludedDescriptors: not null, ExcludedDescriptors: not null, IncludedCustomTags: not null, ExcludedCustomTags: not null, Appraisals: not null, Rating: not null, ReviewCount: not null, Release: not null, Price: not null, Discount: not null }
        && IncludedTags.Concat(ExcludedTags).Concat(IncludedDescriptors).Concat(ExcludedDescriptors).All(x => x is { Name: not null });

    /// <summary>Takes down what has been chosen of everything a view keeps.</summary>
    /// <param name="choices">What the choices were made in.</param>
    /// <returns>The choices.</returns>
    public static FilterSet From(IViewHost choices)
    {
        List<StoreTag> Named(ITagFilter filter, IReadOnlyList<int> ids)
            => ids.Select(x => new StoreTag { Id = x, Name = filter.Name(x)! }).ToList();

        return new()
        {
            IsDetailed = choices.IsDetailed,
            Sort = choices.Sort.Value,
            IncludedOwnership = choices.Ownership.Included,
            ExcludedOwnership = choices.Ownership.Excluded,
            IncludedTags = Named(choices.Tags, choices.Tags.Included),
            ExcludedTags = Named(choices.Tags, choices.Tags.Excluded),
            IncludedDescriptors = Named(choices.Descriptors, choices.Descriptors.Included),
            ExcludedDescriptors = Named(choices.Descriptors, choices.Descriptors.Excluded),
            IncludedCustomTags = choices.CustomTags.Included,
            ExcludedCustomTags = choices.CustomTags.Excluded,
            IncludedTraits = choices.Traits.Included,
            ExcludedTraits = choices.Traits.Excluded,
            Appraisals = choices.Appraisals.Value,
            Rating = choices.Rating.Value,
            ReviewCount = choices.ReviewCount.Value,
            Release = choices.Release.Value,
            Price = choices.Price.Value,
            Discount = choices.Discount.Value
        };
    }

    /// <summary>
    /// Chooses these in filters in place of what they had, clearing the tag search. How games are shown is no filter, and
    /// is left to the caller.
    /// </summary>
    /// <param name="choices">The filters.</param>
    public void ApplyTo(IFilterChoices choices)
    {
        choices.Sort.Choose(Sort);
        choices.Ownership.Choose(IncludedOwnership, ExcludedOwnership);
        choices.Tags.Reset();
        choices.Tags.Choose(IncludedTags, ExcludedTags);
        choices.Descriptors.Reset();
        choices.Descriptors.Choose(IncludedDescriptors, ExcludedDescriptors);
        choices.CustomTags.Choose(IncludedCustomTags, ExcludedCustomTags);
        choices.Traits.Choose(IncludedTraits, ExcludedTraits);
        choices.Appraisals.Choose(Appraisals);
        choices.Rating.Choose(Rating);
        choices.ReviewCount.Choose(ReviewCount);
        choices.Release.Choose(Release);
        choices.Price.Choose(Price);
        choices.Discount.Choose(Discount);
    }

    /// <summary>Tells whether everything a view keeps is as it is here.</summary>
    /// <param name="choices">What the choices are made in.</param>
    /// <returns>Whether keeping what is chosen now would keep this.</returns>
    public bool IsKeptBy(IViewHost choices)
        => choices.IsDetailed == IsDetailed && IsChosenIn(choices);

    /// <summary>Tells whether filters have exactly these chosen.</summary>
    /// <param name="choices">The filters.</param>
    /// <returns>Whether applying these would change nothing that is filtered or ordered by.</returns>
    public bool IsChosenIn(IFilterChoices choices)
        => choices.Sort.Value == Sort && choices.Ownership.Included == IncludedOwnership && choices.Ownership.Excluded == ExcludedOwnership
            && choices.Traits.Included == IncludedTraits && choices.Traits.Excluded == ExcludedTraits
            && Same(choices.Tags.Included, IncludedTags.Select(x => x.Id)) && Same(choices.Tags.Excluded, ExcludedTags.Select(x => x.Id))
            && Same(choices.Descriptors.Included, IncludedDescriptors.Select(x => x.Id)) && Same(choices.Descriptors.Excluded, ExcludedDescriptors.Select(x => x.Id))
            && Same(choices.CustomTags.Included, IncludedCustomTags.Where(choices.CustomTags.IsKnown))
            && Same(choices.CustomTags.Excluded, ExcludedCustomTags.Where(choices.CustomTags.IsKnown))
            && choices.Appraisals.Value == Appraisals && choices.Rating.Value == Rating && choices.ReviewCount.Value == ReviewCount && choices.Release.Value == Release && choices.Price.Value == Price && choices.Discount.Value == Discount;

    private bool Same(IEnumerable<int> chosen, IEnumerable<int> kept)
        => chosen.Order().SequenceEqual(kept.Order());
}
