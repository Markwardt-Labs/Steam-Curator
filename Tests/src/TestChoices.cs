namespace Markwardt.SteamCurator.Tests;

/// <summary>Filters with nothing around them.</summary>
internal sealed class TestChoices : IFilterChoices
{
    /// <inheritdoc />
    public ISortChoice Sort { get; } = new SortChoice();

    /// <inheritdoc />
    public IOwnershipFilter Ownership { get; } = new OwnershipFilter();

    /// <inheritdoc />
    public ITagFilter Tags { get; } = new TagFilter();

    /// <inheritdoc />
    public ICustomTagFilter CustomTags { get; } = new CustomTagFilter(new CustomTags(Mock.Of<ICustomTagStore>()));

    /// <inheritdoc />
    public ITraitFilter Traits { get; } = new TraitFilter();

    /// <inheritdoc />
    public IAppraisalFilter Appraisals { get; } = new AppraisalFilter();

    /// <inheritdoc />
    public IRangeFilter Rating { get; } = new RatingFilter();

    /// <inheritdoc />
    public IReleaseFilter Release { get; } = new ReleaseFilter();

    /// <inheritdoc />
    public IRangeFilter Price { get; } = new PriceFilter();
}
