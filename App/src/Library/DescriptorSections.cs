namespace Markwardt.SteamCurator;

/// <summary>The choice of descriptors, split by whether the notes like or dislike them.</summary>
internal interface IDescriptorSections
{
    /// <summary>Gets those the notes like, the most liked first.</summary>
    IDescriptorSection Positive { get; }

    /// <summary>Gets those the notes dislike, the most disliked first.</summary>
    IDescriptorSection Negative { get; }

    /// <summary>Gets those the notes neither like nor dislike, by name.</summary>
    IDescriptorSection Neutral { get; }

    /// <summary>Splits and orders the descriptors by how much the notes like each.</summary>
    /// <param name="scores">The scores, from -100 to 100, leaving out those that are zero.</param>
    void Rank(IReadOnlyDictionary<int, int> scores);
}

/// <inheritdoc />
internal sealed class DescriptorSections : IDescriptorSections
{
    private readonly ITagFilter filter;
    private Dictionary<int, int> ranked = [];

    /// <summary>Initializes a new instance of the <see cref="DescriptorSections"/> class.</summary>
    /// <param name="filter">Holds what is chosen, and offers every descriptor.</param>
    public DescriptorSections(ITagFilter filter)
    {
        this.filter = filter;
        filter.PropertyChanged += (_, args) =>
        {
            if (args.PropertyName == nameof(ITagFilter.Choices))
            {
                Split();
            }
        };
        filter.Cleared += () =>
        {
            Positive.Search = string.Empty;
            Negative.Search = string.Empty;
            Neutral.Search = string.Empty;
        };
        Split();
    }

    /// <inheritdoc />
    public IDescriptorSection Positive { get; } = new DescriptorSection("POSITIVE DESCRIPTORS");

    /// <inheritdoc />
    public IDescriptorSection Negative { get; } = new DescriptorSection("NEGATIVE DESCRIPTORS");

    /// <inheritdoc />
    public IDescriptorSection Neutral { get; } = new DescriptorSection("NEUTRAL DESCRIPTORS");

    /// <inheritdoc />
    public void Rank(IReadOnlyDictionary<int, int> scores)
    {
        // Listing anew sends the user back to the top of a section, so only for a score that has moved.
        if (scores.Count == ranked.Count && scores.All(x => ranked.GetValueOrDefault(x.Key) == x.Value))
        {
            return;
        }

        ranked = scores.ToDictionary(x => x.Key, x => x.Value);
        Split();
    }

    // The filter offers the chosen ones first and each kind by name, which sorting by strength keeps among equals.
    private void Split()
    {
        List<ITagChoice> ordered = filter.Choices
            .OrderByDescending(x => x.IsIncluded || x.IsExcluded)
            .ThenByDescending(x => Math.Abs(ranked.GetValueOrDefault(x.Id)))
            .ToList();
        Positive.Offer(ordered.Where(x => ranked.GetValueOrDefault(x.Id) > 0).ToList());
        Negative.Offer(ordered.Where(x => ranked.GetValueOrDefault(x.Id) < 0).ToList());
        Neutral.Offer(ordered.Where(x => ranked.GetValueOrDefault(x.Id) == 0).ToList());
    }
}
