namespace Markwardt.SteamCurator;

/// <summary>What recommendations are filtered by, chosen apart from what filters the lists.</summary>
internal interface IRecommendationFilters
{
    /// <summary>Raised when the user changes a choice.</summary>
    event Action? Changed;

    /// <summary>Gets the tag filter.</summary>
    ITagFilter Tags { get; }

    /// <summary>Gets the trait filter.</summary>
    ITraitFilter Traits { get; }

    /// <summary>Gets the filter on the percentage of positive reviews.</summary>
    IRangeFilter Rating { get; }

    /// <summary>Gets the filter on the number of reviews.</summary>
    IRangeFilter ReviewCount { get; }

    /// <summary>Gets the release date filter, which has no shortcut for games yet to be released, as none is suggested.</summary>
    IReleaseFilter Release { get; }

    /// <summary>Gets the price filter.</summary>
    IRangeFilter Price { get; }

    /// <summary>Gets the descriptors a suggestion must have or lack.</summary>
    ITagFilter Descriptors { get; }

    /// <summary>Gets <see cref="Descriptors"/> split by whether the notes like them.</summary>
    IDescriptorSections DescriptorSections { get; }

    /// <summary>Gets the filter on the percentage off that games are on sale at.</summary>
    IRangeFilter Discount { get; }

    /// <summary>Gets how many filters are chosen, counting each tag and trait and each of the others that is set.</summary>
    int ChosenCount { get; }

    /// <summary>Unchooses everything, without raising <see cref="Changed"/>.</summary>
    void Reset();
}

/// <inheritdoc cref="IRecommendationFilters" />
internal sealed class RecommendationFilters : IRecommendationFilters
{
    /// <summary>Initializes a new instance of the <see cref="RecommendationFilters"/> class.</summary>
    public RecommendationFilters()
    {
        Tags = new TagFilter();
        Tags.Changed += () => Changed?.Invoke();
        Traits = new TraitFilter();
        Traits.Changed += () => Changed?.Invoke();
        Rating = new RatingFilter();
        Rating.Changed += () => Changed?.Invoke();
        ReviewCount = new ReviewCountFilter();
        ReviewCount.Changed += () => Changed?.Invoke();
        Release = new ReleaseFilter(false);
        Release.Changed += () => Changed?.Invoke();
        Price = new PriceFilter();
        Price.Changed += () => Changed?.Invoke();
        Discount = new DiscountFilter();
        Discount.Changed += () => Changed?.Invoke();
        Descriptors = new TagFilter();
        DescriptorSections = new DescriptorSections(Descriptors);
        Descriptors.Changed += () => Changed?.Invoke();
    }

    /// <inheritdoc />
    public event Action? Changed;

    /// <inheritdoc />
    public ITagFilter Tags { get; }

    /// <inheritdoc />
    public ITraitFilter Traits { get; }

    /// <inheritdoc />
    public IRangeFilter Rating { get; }

    /// <inheritdoc />
    public IRangeFilter ReviewCount { get; }

    /// <inheritdoc />
    public IReleaseFilter Release { get; }

    /// <inheritdoc />
    public IRangeFilter Price { get; }

    /// <inheritdoc />
    public IRangeFilter Discount { get; }

    /// <inheritdoc />
    public ITagFilter Descriptors { get; }

    /// <inheritdoc />
    public IDescriptorSections DescriptorSections { get; }

    /// <inheritdoc />
    public int ChosenCount => Descriptors.ChosenCount + Tags.ChosenCount + Traits.ChosenCount + new[] { Rating.IsActive, ReviewCount.IsActive, Release.IsActive, Price.IsActive, Discount.IsActive }.Count(x => x);

    /// <inheritdoc />
    public void Reset()
    {
        Tags.Reset();
        Traits.Reset();
        Rating.Reset();
        ReviewCount.Reset();
        Release.Reset();
        Price.Reset();
        Discount.Reset();
        Descriptors.Reset();
    }
}
