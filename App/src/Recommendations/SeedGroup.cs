namespace Markwardt.SteamCurator;

/// <summary>A seed group as the user edits it.</summary>
internal interface ISeedGroup : INotifyPropertyChanged
{
    /// <summary>Gets what the group is called, which goes by its place.</summary>
    string Title { get; }

    /// <summary>Gets what the group draws from and how much it is filtered, in a few words.</summary>
    string Summary { get; }

    /// <summary>Gets the games that are always drawn from.</summary>
    IGamePicker Added { get; }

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
    private bool isOnly;

    /// <summary>Initializes a new instance of the <see cref="SeedGroup"/> class.</summary>
    /// <param name="host">The library, which knows the games to search among.</param>
    /// <param name="added">Told of each game the user adds.</param>
    /// <param name="changed">Told when the user changes the group.</param>
    /// <param name="remove">Takes the group out of the seed.</param>
    public SeedGroup(IRecommendationHost host, Action<NamedGame> added, Action changed, Action<ISeedGroup> remove)
    {
        this.changed = changed;
        Added = new GamePicker(host, game =>
        {
            Summarize();
            added(game);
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
            if (Added.HasGames)
            {
                parts.Add($"{Added.Games.Count} Added");
            }

            if (Draws > 0 || !Added.HasGames)
            {
                parts.Add($"{Draws} Drawn");
            }

            if (Filters.ChosenCount > 0)
            {
                parts.Add(Filters.ChosenCount == 1 ? "1 Filter" : $"{Filters.ChosenCount} Filters");
            }

            return string.Join(", ", parts);
        }
    }

    /// <inheritdoc />
    public IGamePicker Added { get; }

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
    public SeedGroupSetup Capture()
        => new() { Added = Added.Picked, Draws = Draws, Filters = SeedFilters.From(Filters) };

    /// <inheritdoc />
    public void Apply(SeedGroupSetup setup)
    {
        Added.Set(setup.Added);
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
