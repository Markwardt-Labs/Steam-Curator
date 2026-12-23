namespace Markwardt.SteamCurator;

/// <summary>The seed as the user edits it: how the recommendations are run.</summary>
internal interface IRecommendationSeeds : INotifyPropertyChanged
{
    /// <summary>Raised when the user changes the seed, or another is selected.</summary>
    event Action? Changed;

    /// <summary>Gets the seed groups, each of which finds suggestions of its own.</summary>
    IReadOnlyList<ISeedGroup> Groups { get; }

    /// <summary>Gets the filters that apply to every group.</summary>
    IRecommendationFilters Filters { get; }

    /// <summary>Gets the games that are never drawn from.</summary>
    IPicker<NamedGame> Removed { get; }

    /// <summary>Gets how many filters are chosen, of every group and of all of them together.</summary>
    int ChosenCount { get; }

    /// <summary>Gets the command that adds a group.</summary>
    IRelayCommand AddGroupCommand { get; }

    /// <summary>Gets the command that has no group draw any game, leaving the games added as they are.</summary>
    IRelayCommand ZeroCommand { get; }

    /// <summary>Gives every set of filters the store tags there are.</summary>
    /// <param name="tags">The tags.</param>
    void SetTags(IReadOnlyList<StoreTag> tags);

    /// <summary>Gives every set of filters the descriptors there are.</summary>
    /// <param name="descriptors">The descriptors.</param>
    void SetDescriptors(IReadOnlyList<StoreTag> descriptors);

    /// <summary>Divides the descriptors of every set of filters by how much the user likes them.</summary>
    /// <param name="scores">The score of each descriptor.</param>
    void Rank(IReadOnlyDictionary<int, int> scores);

    /// <summary>Gets what the seed runs recommendations with now.</summary>
    /// <returns>The setup.</returns>
    SeedSetup Capture();

    /// <summary>Sets the seed to a setup.</summary>
    /// <param name="setup">The setup.</param>
    void Apply(SeedSetup setup);

    /// <summary>Gets the seed as the recommender takes it.</summary>
    /// <param name="entry">Gets the entry that stands for a game.</param>
    /// <returns>The plan.</returns>
    RecommendationPlan Plan(Func<uint, IGameEntry> entry);

    /// <summary>Puts the seed back to the default, without raising <see cref="Changed"/>.</summary>
    void Reset();
}

/// <inheritdoc cref="IRecommendationSeeds" />
internal sealed partial class RecommendationSeeds : ObservableObject, IRecommendationSeeds
{
    private readonly IRecommendationHost host;
    private IReadOnlyList<StoreTag> tags = [];
    private IReadOnlyList<StoreTag> descriptors = [];
    private IReadOnlyDictionary<int, int> scores = new Dictionary<int, int>();

    /// <summary>Initializes a new instance of the <see cref="RecommendationSeeds"/> class.</summary>
    /// <param name="host">The library, which knows the games to search among.</param>
    public RecommendationSeeds(IRecommendationHost host)
    {
        this.host = host;
        Removed = new Picker<NamedGame>("Find A Game", host.FindNamed, x => x.AppId, x => x.Name, Remove, Change);
        Filters.Changed += Change;
        AddGroupCommand = new RelayCommand(AddGroup);
        ZeroCommand = new RelayCommand(Zero, () => Groups.Any(x => x.Draws > 0));
        Set(new SeedSetup());
    }

    /// <inheritdoc />
    public event Action? Changed;

    /// <inheritdoc />
    [ObservableProperty]
    public partial IReadOnlyList<ISeedGroup> Groups { get; private set; } = [];

    /// <inheritdoc />
    public IRecommendationFilters Filters { get; } = new RecommendationFilters();

    /// <inheritdoc />
    public IPicker<NamedGame> Removed { get; }

    /// <inheritdoc />
    public int ChosenCount => Filters.ChosenCount + Groups.Sum(x => x.Filters.ChosenCount);

    /// <inheritdoc />
    public IRelayCommand AddGroupCommand { get; }

    /// <inheritdoc />
    public IRelayCommand ZeroCommand { get; }

    /// <inheritdoc />
    public void SetTags(IReadOnlyList<StoreTag> tags)
    {
        this.tags = tags;
        foreach (IRecommendationFilters filters in AllFilters())
        {
            filters.Tags.SetTags(tags);
        }
    }

    /// <inheritdoc />
    public void SetDescriptors(IReadOnlyList<StoreTag> descriptors)
    {
        this.descriptors = descriptors;
        Filters.Descriptors.SetTags(descriptors);
        foreach (ISeedGroup group in Groups)
        {
            group.SetDescriptors(descriptors);
        }
    }

    /// <inheritdoc />
    public void Rank(IReadOnlyDictionary<int, int> scores)
    {
        this.scores = scores;
        foreach (IRecommendationFilters filters in AllFilters())
        {
            filters.DescriptorSections.Rank(scores);
        }
    }

    /// <inheritdoc />
    public SeedSetup Capture()
        => new() { Groups = Groups.Select(x => x.Capture()).ToList(), Filters = SeedFilters.From(Filters), Removed = Removed.Picked };

    /// <inheritdoc />
    public void Apply(SeedSetup setup)
    {
        Set(setup);
        Change();
    }

    /// <inheritdoc />
    public RecommendationPlan Plan(Func<uint, IGameEntry> entry)
        => new()
        {
            Groups = Groups.Select((x, i) => new GroupPlan
            {
                Number = i + 1,
                Added = x.Added.Picked.Select(y => entry(y.AppId)).ToList(),
                Draws = x.Draws,
                Favored = x.Favored.Picked.Select(y => y.Id).Where(y => descriptors.Any(z => z.Id == y)).ToList(),
                Rejected = x.Rejected.Picked.Select(y => entry(y.AppId)).ToList(),
                Filter = GameFilter.From(Filters, x.Filters)
            }).ToList(),
            Removed = Removed.Picked.Select(x => x.AppId).ToHashSet()
        };

    /// <inheritdoc />
    public void Reset()
    {
        Set(new SeedSetup());
        Summarize();
    }

    private void Set(SeedSetup setup)
    {
        // Groups are kept and set anew, so that those the user has open stay open.
        List<ISeedGroup> groups = [.. Groups.Take(setup.Groups.Count)];
        while (groups.Count < setup.Groups.Count)
        {
            groups.Add(Create());
        }

        for (int i = 0; i < groups.Count; i++)
        {
            groups[i].Apply(setup.Groups[i]);
        }

        setup.Filters.ApplyTo(Filters);
        Removed.Set(setup.Removed);
        Offer(groups);
    }

    private ISeedGroup Create()
    {
        SeedGroup group = new(host, Add, Change, RemoveGroup);
        group.Filters.Tags.SetTags(tags);
        group.SetDescriptors(descriptors);
        group.Filters.DescriptorSections.Rank(scores);
        return group;
    }

    private void Offer(IReadOnlyList<ISeedGroup> groups)
    {
        for (int i = 0; i < groups.Count; i++)
        {
            groups[i].Place(i + 1, groups.Count == 1);
        }

        if (!groups.SequenceEqual(Groups))
        {
            Groups = groups;
        }
    }

    private void AddGroup()
    {
        ISeedGroup group = Create();
        Offer([.. Groups, group]);
        Change();
    }

    private void RemoveGroup(ISeedGroup group)
    {
        if (Groups.Count > 1)
        {
            Offer(Groups.Where(x => x != group).ToList());
            Change();
        }
    }

    private void Zero()
    {
        foreach (ISeedGroup group in Groups)
        {
            group.Zero();
        }

        Change();
    }

    // A game added to a group is one to draw from, and so no longer one never to.
    private void Add(NamedGame game)
    {
        Removed.Drop(game.AppId);
        Change();
    }

    private void Remove(NamedGame game)
    {
        foreach (ISeedGroup group in Groups)
        {
            group.Added.Drop(game.AppId);
        }

        Change();
    }

    private IEnumerable<IRecommendationFilters> AllFilters()
        => Groups.Select(x => x.Filters).Prepend(Filters);

    private void Summarize()
    {
        OnPropertyChanged(nameof(ChosenCount));
        ZeroCommand.NotifyCanExecuteChanged();
    }

    private void Change()
    {
        Summarize();
        Changed?.Invoke();
    }
}
