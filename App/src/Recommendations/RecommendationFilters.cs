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

    /// <summary>Gets how many tags and traits are chosen.</summary>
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
    }

    /// <inheritdoc />
    public event Action? Changed;

    /// <inheritdoc />
    public ITagFilter Tags { get; }

    /// <inheritdoc />
    public ITraitFilter Traits { get; }

    /// <inheritdoc />
    public int ChosenCount => Tags.ChosenCount + Traits.ChosenCount;

    /// <inheritdoc />
    public void Reset()
    {
        Tags.Reset();
        Traits.Reset();
    }
}
