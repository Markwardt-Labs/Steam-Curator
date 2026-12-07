namespace Markwardt.SteamCurator;

/// <summary>The choice of custom tags that listed games must and must not have.</summary>
internal interface ICustomTagFilter : INotifyPropertyChanged
{
    /// <summary>Raised when the chosen tags change.</summary>
    event Action? Changed;

    /// <summary>Gets every custom tag, by name.</summary>
    IReadOnlyList<ICustomTagChoice> Choices { get; }

    /// <summary>Gets the tags games must all have.</summary>
    IReadOnlyList<int> Included { get; }

    /// <summary>Gets the tags games must not have any of.</summary>
    IReadOnlyList<int> Excluded { get; }

    /// <summary>Gets how many tags are chosen, included and excluded together.</summary>
    int ChosenCount { get; }

    /// <summary>Gets a few words for what is chosen, or empty.</summary>
    string Summary { get; }

    /// <summary>Gets the command that asks for the name of a new tag.</summary>
    IRelayCommand CreateCommand { get; }

    /// <summary>Tells whether there is a tag with this id.</summary>
    /// <param name="tagId">The id.</param>
    /// <returns>Whether there is.</returns>
    bool IsKnown(int tagId);

    /// <summary>
    /// Includes and excludes exactly the given tags, without raising <see cref="Changed"/>. Ids of tags there are none of,
    /// such as deleted ones, are left out.
    /// </summary>
    /// <param name="included">The tags games must all have.</param>
    /// <param name="excluded">The tags games must not have any of.</param>
    void Choose(IReadOnlyList<int> included, IReadOnlyList<int> excluded);

    /// <summary>Tells whether a game with the given tags passes the filter.</summary>
    /// <param name="tags">The game's custom tags.</param>
    /// <returns>Whether it has every included tag and no excluded one.</returns>
    bool Matches(IReadOnlyList<CustomTag> tags);

    /// <summary>
    /// Rereads the tags there are, keeping what is chosen. Raises <see cref="Changed"/> if a chosen one is gone.
    /// </summary>
    void Refresh();

    /// <summary>Clears the choices, without raising <see cref="Changed"/>.</summary>
    void Reset();
}

/// <inheritdoc cref="ICustomTagFilter" />
internal sealed class CustomTagFilter : ObservableObject, ICustomTagFilter
{
    private readonly ICustomTags tags;

    /// <summary>Initializes a new instance of the <see cref="CustomTagFilter"/> class.</summary>
    /// <param name="tags">The tags to choose from.</param>
    public CustomTagFilter(ICustomTags tags)
    {
        this.tags = tags;
        Refresh();
    }

    /// <inheritdoc />
    public event Action? Changed;

    /// <inheritdoc />
    public IReadOnlyList<ICustomTagChoice> Choices { get; private set; } = [];

    /// <inheritdoc />
    public IReadOnlyList<int> Included => Choices.Where(x => x.Choice.IsIncluded).Select(x => x.Choice.Id).ToList();

    /// <inheritdoc />
    public IReadOnlyList<int> Excluded => Choices.Where(x => x.Choice.IsExcluded).Select(x => x.Choice.Id).ToList();

    /// <inheritdoc />
    public int ChosenCount => Choices.Count(x => x.Choice.IsIncluded || x.Choice.IsExcluded);

    /// <inheritdoc />
    public string Summary
    {
        get
        {
            List<ITagChoice> chosen = Choices.Select(x => x.Choice).Where(x => x.IsIncluded || x.IsExcluded).ToList();
            return chosen.Count switch
            {
                0 => string.Empty,
                1 => chosen[0].IsIncluded ? chosen[0].Name : $"No {chosen[0].Name}",
                _ => $"{chosen.Count} Chosen"
            };
        }
    }

    /// <inheritdoc />
    public IRelayCommand CreateCommand => tags.CreateCommand;

    /// <inheritdoc />
    public bool IsKnown(int tagId)
        => Choices.Any(x => x.Choice.Id == tagId);

    /// <inheritdoc />
    public void Choose(IReadOnlyList<int> included, IReadOnlyList<int> excluded)
    {
        foreach (ITagChoice choice in Choices.Select(x => x.Choice))
        {
            bool isExcluded = excluded.Contains(choice.Id);
            choice.Set(!isExcluded && included.Contains(choice.Id), isExcluded);
        }

        Count();
    }

    /// <inheritdoc />
    public bool Matches(IReadOnlyList<CustomTag> tags)
    {
        HashSet<int> ids = [.. tags.Select(x => x.Id)];
        return Included.All(ids.Contains) && !Excluded.Any(ids.Contains);
    }

    /// <inheritdoc />
    public void Refresh()
    {
        IReadOnlyList<int> included = Included;
        IReadOnlyList<int> excluded = Excluded;
        Choices = tags.All.Select(Offer).ToList();
        OnPropertyChanged(nameof(Choices));
        Count();
        // Compared as sets, since a rename can move a tag among the others.
        if (!included.Order().SequenceEqual(Included.Order()) || !excluded.Order().SequenceEqual(Excluded.Order()))
        {
            Changed?.Invoke();
        }
    }

    /// <inheritdoc />
    public void Reset()
        => Choose([], []);

    private ICustomTagChoice Offer(CustomTag tag)
    {
        ITagChoice? known = Choices.FirstOrDefault(x => x.Choice.Id == tag.Id)?.Choice;
        if (known is null || known.Name != tag.Name)
        {
            TagChoice choice = new(new() { Id = tag.Id, Name = tag.Name });
            choice.Set(known?.IsIncluded == true, known?.IsExcluded == true);
            choice.Changed += () =>
            {
                Count();
                Changed?.Invoke();
            };
            known = choice;
        }

        return new CustomTagChoice(known, () => tags.AskRename(tag), () => tags.AskDelete(tag));
    }

    private void Count()
    {
        OnPropertyChanged(nameof(ChosenCount));
        OnPropertyChanged(nameof(Summary));
    }
}
