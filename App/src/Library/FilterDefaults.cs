namespace Markwardt.SteamCurator;

/// <summary>The tags and traits an account's lists are filtered by to begin with.</summary>
internal sealed record FilterDefaults
{
    /// <summary>Gets the tags games must all have. Their names are kept to show them before the store has been read.</summary>
    public IReadOnlyList<StoreTag> IncludedTags { get; init; } = [];

    /// <summary>Gets the tags games must not have any of.</summary>
    public IReadOnlyList<StoreTag> ExcludedTags { get; init; } = [];

    /// <summary>Gets the traits games must all have.</summary>
    public GameTraits IncludedTraits { get; init; }

    /// <summary>Gets the traits games must not have any of.</summary>
    public GameTraits ExcludedTraits { get; init; }

    /// <summary>Gets whether nothing is filtered by.</summary>
    public bool IsEmpty => IncludedTags.Count == 0 && ExcludedTags.Count == 0 && IncludedTraits == GameTraits.None && ExcludedTraits == GameTraits.None;

    /// <summary>Takes down what filters have chosen.</summary>
    /// <param name="choices">The filters.</param>
    /// <returns>Their choices.</returns>
    public static FilterDefaults From(IFilterChoices choices)
    {
        List<StoreTag> Named(IReadOnlyList<int> ids)
            => ids.Select(x => new StoreTag { Id = x, Name = choices.Tags.Name(x)! }).ToList();

        return new()
        {
            IncludedTags = Named(choices.Tags.Included),
            ExcludedTags = Named(choices.Tags.Excluded),
            IncludedTraits = choices.Traits.Included,
            ExcludedTraits = choices.Traits.Excluded
        };
    }

    /// <summary>Chooses these in filters in place of what they had, clearing the tag search.</summary>
    /// <param name="choices">The filters.</param>
    public void ApplyTo(IFilterChoices choices)
    {
        choices.Tags.Reset();
        choices.Tags.Choose(IncludedTags, ExcludedTags);
        choices.Traits.Choose(IncludedTraits, ExcludedTraits);
    }

    /// <summary>Tells whether filters have exactly these chosen.</summary>
    /// <param name="choices">The filters.</param>
    /// <returns>Whether applying these would change nothing that is filtered by.</returns>
    public bool IsChosenIn(IFilterChoices choices)
        => choices.Traits.Included == IncludedTraits && choices.Traits.Excluded == ExcludedTraits
            && Same(choices.Tags.Included, IncludedTags) && Same(choices.Tags.Excluded, ExcludedTags);

    private bool Same(IReadOnlyList<int> ids, IReadOnlyList<StoreTag> tags)
        => ids.Order().SequenceEqual(tags.Select(x => x.Id).Order());
}
