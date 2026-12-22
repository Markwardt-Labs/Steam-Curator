namespace Markwardt.SteamCurator;

/// <summary>One part of the choice of descriptors: those the notes like, those they dislike, or the rest.</summary>
internal interface IDescriptorSection : INotifyPropertyChanged
{
    /// <summary>Gets its heading.</summary>
    string Title { get; }

    /// <summary>Gets or sets the text that offered names must contain.</summary>
    string Search { get; set; }

    /// <summary>
    /// Gets the descriptors offered: the chosen ones first, then those matching <see cref="Search"/>, each the more strongly
    /// liked or disliked first.
    /// </summary>
    IReadOnlyList<ITagChoice> Choices { get; }

    /// <summary>Gets a few words for what is chosen here, or empty.</summary>
    string Summary { get; }

    /// <summary>Replaces what belongs here.</summary>
    /// <param name="choices">The descriptors, in the order they are offered.</param>
    void Offer(IReadOnlyList<ITagChoice> choices);
}

/// <inheritdoc cref="IDescriptorSection" />
/// <param name="title">The heading.</param>
internal sealed partial class DescriptorSection(string title) : ObservableObject, IDescriptorSection
{
    private IReadOnlyList<ITagChoice> all = [];

    /// <inheritdoc />
    public string Title => title;

    /// <inheritdoc />
    [ObservableProperty]
    public partial string Search { get; set; } = string.Empty;

    /// <inheritdoc />
    [ObservableProperty]
    public partial IReadOnlyList<ITagChoice> Choices { get; private set; } = [];

    /// <inheritdoc />
    [ObservableProperty]
    public partial string Summary { get; private set; } = string.Empty;

    /// <inheritdoc />
    public void Offer(IReadOnlyList<ITagChoice> choices)
    {
        all = choices;
        List<ITagChoice> included = all.Where(x => x.IsIncluded).ToList();
        List<ITagChoice> excluded = all.Where(x => x.IsExcluded).ToList();
        Summary = (included.Count, excluded.Count) switch
        {
            (0, 0) => string.Empty,
            (1, 0) => included[0].Name,
            (0, 1) => $"No {excluded[0].Name}",
            _ => $"{included.Count + excluded.Count} Chosen"
        };
        List();
    }

    partial void OnSearchChanged(string value)
        => List();

    private void List()
    {
        string search = (Search ?? string.Empty).Trim();
        Choices = all.Where(x => x.IsIncluded || x.IsExcluded || x.Name.Contains(search, StringComparison.CurrentCultureIgnoreCase)).ToList();
    }
}
