namespace Markwardt.SteamCurator;

/// <summary>Something whose filters the user can choose.</summary>
internal interface IFilterChoices
{
    /// <summary>Gets the choice of what games are ordered by.</summary>
    ISortChoice Sort { get; }

    /// <summary>Gets the filter on how games stand with the account.</summary>
    IOwnershipFilter Ownership { get; }

    /// <summary>Gets the tag filter.</summary>
    ITagFilter Tags { get; }

    /// <summary>Gets the descriptors games must have or not have.</summary>
    ITagFilter Descriptors { get; }

    /// <summary>Gets <see cref="Descriptors"/> split by whether the notes like them.</summary>
    IDescriptorSections DescriptorSections { get; }

    /// <summary>Gets the trait filter.</summary>
    ITraitFilter Traits { get; }

    /// <summary>Gets the appraisal filter.</summary>
    IAppraisalFilter Appraisals { get; }

    /// <summary>Gets the filter on the percentage of positive reviews.</summary>
    IRangeFilter Rating { get; }

    /// <summary>Gets the filter on the number of reviews.</summary>
    IRangeFilter ReviewCount { get; }

    /// <summary>Gets the release date filter.</summary>
    IReleaseFilter Release { get; }

    /// <summary>Gets the price filter.</summary>
    IRangeFilter Price { get; }

    /// <summary>Gets the filter on the percentage off that games are on sale at.</summary>
    IRangeFilter Discount { get; }
}
