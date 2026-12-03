namespace Markwardt.SteamCurator;

/// <summary>The choice of tags that listed games must and must not have.</summary>
internal interface ITagFilter : INotifyPropertyChanged
{
    /// <summary>Raised when the chosen tags change.</summary>
    event Action? Changed;

    /// <summary>Gets or sets the text that offered tag names must contain.</summary>
    string Search { get; set; }

    /// <summary>Gets the offered tags: the chosen ones first, then those matching <see cref="Search"/>.</summary>
    IReadOnlyList<ITagChoice> Choices { get; }

    /// <summary>Gets the tags games must all have.</summary>
    IReadOnlyList<int> Included { get; }

    /// <summary>Gets the tags games must not have any of.</summary>
    IReadOnlyList<int> Excluded { get; }

    /// <summary>Gets whether any tag is chosen.</summary>
    bool HasChosen { get; }

    /// <summary>Gets how many tags are chosen, included and excluded together.</summary>
    int ChosenCount { get; }

    /// <summary>Gets the command that stops filtering by tags.</summary>
    IRelayCommand ClearCommand { get; }

    /// <summary>Gets a tag's name.</summary>
    /// <param name="tagId">The tag.</param>
    /// <returns>The name, or null if the tag is not known.</returns>
    string? Name(int tagId);

    /// <summary>Replaces the offered tags, keeping what is chosen.</summary>
    /// <param name="tags">The tags.</param>
    void SetTags(IReadOnlyList<StoreTag> tags);

    /// <summary>Tells whether a game with the given tags passes the filter.</summary>
    /// <param name="tagIds">The game's tags.</param>
    /// <returns>Whether it has every included tag and no excluded one.</returns>
    bool Matches(IReadOnlyList<int> tagIds);

    /// <summary>Clears the choices and the search, without raising <see cref="Changed"/>.</summary>
    void Reset();
}

/// <inheritdoc cref="ITagFilter" />
internal sealed partial class TagFilter : ObservableObject, ITagFilter
{
    private Dictionary<int, ITagChoice> all = [];
    private List<StoreTag> offered = [];

    /// <summary>Initializes a new instance of the <see cref="TagFilter"/> class.</summary>
    public TagFilter()
        => ClearCommand = new RelayCommand(Clear);

    /// <inheritdoc />
    public event Action? Changed;

    /// <inheritdoc />
    [ObservableProperty]
    public partial string Search { get; set; } = string.Empty;

    /// <inheritdoc />
    [ObservableProperty]
    public partial IReadOnlyList<ITagChoice> Choices { get; private set; } = [];

    /// <inheritdoc />
    public IReadOnlyList<int> Included { get; private set; } = [];

    /// <inheritdoc />
    public IReadOnlyList<int> Excluded { get; private set; } = [];

    /// <inheritdoc />
    public bool HasChosen => ChosenCount > 0;

    /// <inheritdoc />
    public int ChosenCount => Included.Count + Excluded.Count;

    /// <inheritdoc />
    public IRelayCommand ClearCommand { get; }

    /// <inheritdoc />
    public string? Name(int tagId)
        => all.GetValueOrDefault(tagId)?.Name;

    /// <inheritdoc />
    public void SetTags(IReadOnlyList<StoreTag> tags)
    {
        // Offering the same tags again would only send the user back to the top of them.
        if (tags.SequenceEqual(offered))
        {
            return;
        }

        offered = [.. tags];
        Dictionary<int, ITagChoice> replaced = [];
        foreach (StoreTag tag in tags)
        {
            if (!all.TryGetValue(tag.Id, out ITagChoice? choice))
            {
                choice = new TagChoice(tag);
                choice.Changed += OnChoiceChanged;
            }

            replaced[tag.Id] = choice;
        }

        // A chosen tag stays even if the store no longer lists it, so that it can still be unchosen.
        foreach (ITagChoice chosen in all.Values.Where(x => x.IsIncluded || x.IsExcluded))
        {
            replaced.TryAdd(chosen.Id, chosen);
        }

        all = replaced;
        Offer();
    }

    /// <inheritdoc />
    public bool Matches(IReadOnlyList<int> tagIds)
        => Included.All(tagIds.Contains) && !Excluded.Any(tagIds.Contains);

    /// <inheritdoc />
    public void Reset()
    {
        foreach (ITagChoice choice in all.Values)
        {
            choice.Reset();
        }

        Search = string.Empty;
        Offer();
    }

    partial void OnSearchChanged(string value)
        => Offer();

    private void Clear()
    {
        Reset();
        Changed?.Invoke();
    }

    private void OnChoiceChanged()
    {
        Offer();
        Changed?.Invoke();
    }

    private void Offer()
    {
        Included = all.Values.Where(x => x.IsIncluded).Select(x => x.Id).ToList();
        Excluded = all.Values.Where(x => x.IsExcluded).Select(x => x.Id).ToList();
        string search = Search.Trim();
        Choices = all.Values
            .Where(x => x.IsIncluded || x.IsExcluded || x.Name.Contains(search, StringComparison.CurrentCultureIgnoreCase))
            .OrderByDescending(x => x.IsIncluded || x.IsExcluded)
            .ThenBy(x => x.Name, StringComparer.CurrentCultureIgnoreCase)
            .ToList();
        OnPropertyChanged(nameof(HasChosen));
        OnPropertyChanged(nameof(ChosenCount));
    }
}
