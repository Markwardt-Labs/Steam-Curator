namespace Markwardt.SteamCurator;

/// <summary>A seed group as the user edits it.</summary>
internal interface ISeedGroup : INotifyPropertyChanged
{
    /// <summary>Gets what the group is called, which goes by its place.</summary>
    string Title { get; }

    /// <summary>Gets what the group draws from and how much it is filtered, in a few words.</summary>
    string Summary { get; }

    /// <summary>Gets the games that are always drawn from.</summary>
    IPicker<NamedGame> Added { get; }

    /// <summary>Gets the descriptors the user wants more of.</summary>
    IPicker<NamedDescriptor> Favored { get; }

    /// <summary>Gets whether there are descriptors to want more of.</summary>
    bool HasDescriptors { get; }

    /// <summary>Gets the games the suggestions are to be less like.</summary>
    IPicker<NamedGame> Rejected { get; }

    /// <summary>Gets how many games are drawn on top of the added ones.</summary>
    int Draws { get; }

    /// <summary>Gets the filters of the group alone.</summary>
    IRecommendationFilters Filters { get; }

    /// <summary>Gets the command that draws one game fewer.</summary>
    IRelayCommand FewerCommand { get; }

    /// <summary>Gets the command that draws one game more.</summary>
    IRelayCommand MoreCommand { get; }

    /// <summary>Gets the command that takes the group out of the seed, which the only group cannot be.</summary>
    IRelayCommand RemoveCommand { get; }

    /// <summary>Gives the group the descriptors there are.</summary>
    /// <param name="descriptors">The descriptors.</param>
    void SetDescriptors(IReadOnlyList<StoreTag> descriptors);

    /// <summary>
    /// Has the group's suggestions be less like a game, without telling of it as a change of the seed, as the suggestions on
    /// screen take it in at once.
    /// </summary>
    /// <param name="game">The game.</param>
    void Reject(NamedGame game);

    /// <summary>Gets what a seed keeps of the group.</summary>
    /// <returns>The setup.</returns>
    SeedGroupSetup Capture();

    /// <summary>Sets the group to a setup, without telling of it as the user's doing.</summary>
    /// <param name="setup">The setup.</param>
    void Apply(SeedGroupSetup setup);

    /// <summary>Draws no game, leaving the added ones, without telling of it as the user's doing.</summary>
    void Zero();

    /// <summary>Tells the group its place among the groups.</summary>
    /// <param name="number">The place, the first being one.</param>
    /// <param name="isOnly">Whether there is no other group.</param>
    void Place(int number, bool isOnly);
}

/// <inheritdoc cref="ISeedGroup" />
internal sealed partial class SeedGroup : ObservableObject, ISeedGroup
{
    private readonly Action changed;
    private readonly int maximum = 30;
    private IReadOnlyList<StoreTag> descriptors = [];
    private bool isOnly;
    private bool isRejecting;

    /// <summary>Initializes a new instance of the <see cref="SeedGroup"/> class.</summary>
    /// <param name="host">The library, which knows the games to search among.</param>
    /// <param name="added">Told of each game the user adds.</param>
    /// <param name="changed">Told when the user changes the group.</param>
    /// <param name="remove">Takes the group out of the seed.</param>
    public SeedGroup(IRecommendationHost host, Action<NamedGame> added, Action changed, Action<ISeedGroup> remove)
    {
        this.changed = changed;
        Added = new Picker<NamedGame>("Find A Game", host.FindNamed, x => x.AppId, x => x.Name, game =>
        {
            Rejected!.Drop(game.AppId);
            Summarize();
            added(game);
        }, Change);
        Favored = new Picker<NamedDescriptor>("Find A Descriptor", FindDescriptors, x => (uint)x.Id, x => x.Name, _ => Change(), Change);
        Rejected = new Picker<NamedGame>("Find A Game", host.FindNamed, x => x.AppId, x => x.Name, game =>
        {
            Added.Drop(game.AppId);
            if (isRejecting)
            {
                Summarize();
            }
            else
            {
                Change();
            }
        }, Change);
        Filters.Changed += Change;
        FewerCommand = new RelayCommand(() => Draw(Draws - 1), () => Draws > 0);
        MoreCommand = new RelayCommand(() => Draw(Draws + 1), () => Draws < maximum);
        RemoveCommand = new RelayCommand(() => remove(this), () => !isOnly);
        Draws = new SeedGroupSetup().Draws;
    }

    /// <inheritdoc />
    [ObservableProperty]
    public partial string Title { get; private set; } = string.Empty;

    /// <inheritdoc />
    public string Summary
    {
        get
        {
            List<string> parts = [];
            if (Added.HasItems)
            {
                parts.Add($"{Added.Items.Count} Added");
            }

            if (Draws > 0 || !Added.HasItems)
            {
                parts.Add($"{Draws} Drawn");
            }

            if (Favored.HasItems)
            {
                parts.Add($"{Favored.Items.Count} More Of");
            }

            if (Rejected.HasItems)
            {
                parts.Add($"{Rejected.Items.Count} Less Like");
            }

            if (Filters.ChosenCount > 0)
            {
                parts.Add(Filters.ChosenCount == 1 ? "1 Filter" : $"{Filters.ChosenCount} Filters");
            }

            return string.Join(", ", parts);
        }
    }

    /// <inheritdoc />
    public IPicker<NamedGame> Added { get; }

    /// <inheritdoc />
    public IPicker<NamedDescriptor> Favored { get; }

    /// <inheritdoc />
    public bool HasDescriptors => descriptors.Count > 0;

    /// <inheritdoc />
    public IPicker<NamedGame> Rejected { get; }

    /// <inheritdoc />
    [ObservableProperty]
    public partial int Draws { get; private set; }

    /// <inheritdoc />
    public IRecommendationFilters Filters { get; } = new RecommendationFilters();

    /// <inheritdoc />
    public IRelayCommand FewerCommand { get; }

    /// <inheritdoc />
    public IRelayCommand MoreCommand { get; }

    /// <inheritdoc />
    public IRelayCommand RemoveCommand { get; }

    /// <inheritdoc />
    public void SetDescriptors(IReadOnlyList<StoreTag> descriptors)
    {
        this.descriptors = descriptors;
        Filters.Descriptors.SetTags(descriptors);
        OnPropertyChanged(nameof(HasDescriptors));

        // What was picked is listed by what it is called now.
        Favored.Set(Favored.Picked.Select(x => x with { Name = descriptors.FirstOrDefault(y => y.Id == x.Id)?.Name ?? x.Name }).ToList());
    }

    /// <inheritdoc />
    public void Reject(NamedGame game)
    {
        isRejecting = true;
        Rejected.Add(game);
        isRejecting = false;
    }

    /// <inheritdoc />
    public SeedGroupSetup Capture()
        => new() { Added = Added.Picked, Draws = Draws, Favored = Favored.Picked, Rejected = Rejected.Picked, Filters = SeedFilters.From(Filters) };

    /// <inheritdoc />
    public void Apply(SeedGroupSetup setup)
    {
        Added.Set(setup.Added);
        Favored.Set(setup.Favored);
        Rejected.Set(setup.Rejected);
        setup.Filters.ApplyTo(Filters);
        Set(Math.Clamp(setup.Draws, 0, maximum));
    }

    /// <inheritdoc />
    public void Zero()
        => Set(0);

    /// <inheritdoc />
    public void Place(int number, bool isOnly)
    {
        Title = $"GROUP {number}";
        this.isOnly = isOnly;
        RemoveCommand.NotifyCanExecuteChanged();
    }

    // Those whose name begins with the text first.
    private IReadOnlyList<NamedDescriptor> FindDescriptors(string term, int limit)
        => descriptors.Where(x => x.Name.Contains(term, StringComparison.CurrentCultureIgnoreCase))
            .OrderByDescending(x => x.Name.StartsWith(term, StringComparison.CurrentCultureIgnoreCase))
            .ThenBy(x => x.Name, StringComparer.CurrentCultureIgnoreCase)
            .Take(limit)
            .Select(x => new NamedDescriptor { Id = x.Id, Name = x.Name })
            .ToList();

    private void Draw(int draws)
    {
        Set(draws);
        changed();
    }

    private void Set(int draws)
    {
        Draws = draws;
        FewerCommand.NotifyCanExecuteChanged();
        MoreCommand.NotifyCanExecuteChanged();
        Summarize();
    }

    private void Change()
    {
        Summarize();
        changed();
    }

    private void Summarize()
        => OnPropertyChanged(nameof(Summary));
}
