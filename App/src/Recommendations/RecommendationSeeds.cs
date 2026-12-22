namespace Markwardt.SteamCurator;

/// <summary>What the recommendations are drawn from: how many games of each positive appraisal, and games added and removed by hand.</summary>
internal interface IRecommendationSeeds : INotifyPropertyChanged
{
    /// <summary>Raised when the user changes the seeds.</summary>
    event Action? Changed;

    /// <summary>Gets how many games are drawn at random of each positive appraisal, best first.</summary>
    IReadOnlyList<ISeedCount> Counts { get; }

    /// <summary>Gets the games that are always used.</summary>
    IReadOnlyList<ISeedGame> Added { get; }

    /// <summary>Gets the games that are never drawn.</summary>
    IReadOnlyList<ISeedGame> Removed { get; }

    /// <summary>Gets whether any game is added.</summary>
    bool HasAdded { get; }

    /// <summary>Gets whether any game is removed.</summary>
    bool HasRemoved { get; }

    /// <summary>Gets or sets the text games are searched for by.</summary>
    string Search { get; set; }

    /// <summary>Gets the games found by <see cref="Search"/>, to add or remove.</summary>
    IReadOnlyList<ISeedMatch> Matches { get; }

    /// <summary>Gets whether the seeds are as they are unless the user changes them.</summary>
    bool IsDefault { get; }

    /// <summary>Gets what is different from the default, or <c>Default</c>.</summary>
    string Summary { get; }

    /// <summary>Gets the command that draws no game of any appraisal, leaving the games added and removed as they are.</summary>
    IRelayCommand ZeroCommand { get; }

    /// <summary>Gets the command that puts the seeds back to the default.</summary>
    IRelayCommand ResetCommand { get; }

    /// <summary>Gets the seeds as the recommender takes them.</summary>
    /// <param name="entry">Gets the entry that stands for a game.</param>
    /// <returns>The choice.</returns>
    SeedChoice Choose(Func<uint, IGameEntry> entry);

    /// <summary>Puts the seeds back to the default and clears the search, without raising <see cref="Changed"/>.</summary>
    void Reset();
}

/// <inheritdoc cref="IRecommendationSeeds" />
internal sealed partial class RecommendationSeeds : ObservableObject, IRecommendationSeeds
{
    private readonly IRecommendationHost host;
    private readonly SeedChoice defaults = new();
    private readonly int matchLimit = 8;
    private readonly List<(uint AppId, string Name)> added = [];
    private readonly List<(uint AppId, string Name)> removed = [];

    /// <summary>Initializes a new instance of the <see cref="RecommendationSeeds"/> class.</summary>
    /// <param name="host">The library, which knows the games to search among.</param>
    public RecommendationSeeds(IRecommendationHost host)
    {
        this.host = host;
        int maximum = 30;
        Counts = [.. defaults.Shares.Select(x => new SeedCount(x.Appraisal, x.Count, maximum, Change))];
        ZeroCommand = new RelayCommand(Zero, () => Counts.Any(x => x.Count > 0));
        ResetCommand = new RelayCommand(Restore);
    }

    /// <inheritdoc />
    public event Action? Changed;

    /// <inheritdoc />
    public IReadOnlyList<ISeedCount> Counts { get; }

    /// <inheritdoc />
    [ObservableProperty]
    public partial IReadOnlyList<ISeedGame> Added { get; private set; } = [];

    /// <inheritdoc />
    [ObservableProperty]
    public partial IReadOnlyList<ISeedGame> Removed { get; private set; } = [];

    /// <inheritdoc />
    public bool HasAdded => added.Count > 0;

    /// <inheritdoc />
    public bool HasRemoved => removed.Count > 0;

    /// <inheritdoc />
    [ObservableProperty]
    public partial string Search { get; set; } = string.Empty;

    /// <inheritdoc />
    [ObservableProperty]
    public partial IReadOnlyList<ISeedMatch> Matches { get; private set; } = [];

    /// <inheritdoc />
    public bool IsDefault => added.Count == 0 && removed.Count == 0 && AreCountsDefault;

    /// <inheritdoc />
    public string Summary
    {
        get
        {
            List<string> parts = [];
            if (!AreCountsDefault)
            {
                parts.Add($"{string.Join("/", Counts.Select(x => x.Count))} Drawn");
            }

            if (added.Count > 0)
            {
                parts.Add($"{added.Count} Added");
            }

            if (removed.Count > 0)
            {
                parts.Add($"{removed.Count} Removed");
            }

            return parts.Count == 0 ? "Default" : string.Join(", ", parts);
        }
    }

    /// <inheritdoc />
    public IRelayCommand ZeroCommand { get; }

    /// <inheritdoc />
    public IRelayCommand ResetCommand { get; }

    private bool AreCountsDefault => Counts.Select(x => (x.Appraisal, x.Count)).SequenceEqual(defaults.Shares);

    /// <inheritdoc />
    public SeedChoice Choose(Func<uint, IGameEntry> entry)
        => new()
        {
            Shares = [.. Counts.Select(x => (x.Appraisal, x.Count))],
            Added = [.. added.Select(x => entry(x.AppId))],
            Removed = removed.Select(x => x.AppId).ToHashSet()
        };

    /// <inheritdoc />
    public void Reset()
    {
        foreach (ISeedCount count in Counts)
        {
            count.Set(defaults.Shares.Single(x => x.Appraisal == count.Appraisal).Count);
        }

        added.Clear();
        removed.Clear();
        Search = string.Empty;
        Refresh();
    }

    partial void OnSearchChanged(string value)
        => FindMatches();

    private void Zero()
    {
        foreach (ISeedCount count in Counts)
        {
            count.Set(0);
        }

        Change();
    }

    private void Restore()
    {
        Reset();
        Changed?.Invoke();
    }

    private void Change()
    {
        Refresh();
        Changed?.Invoke();
    }

    private void Add(uint appId, string name)
    {
        removed.RemoveAll(x => x.AppId == appId);
        if (!added.Any(x => x.AppId == appId))
        {
            added.Add((appId, name));
        }

        Change();
    }

    private void Remove(uint appId, string name)
    {
        added.RemoveAll(x => x.AppId == appId);
        if (!removed.Any(x => x.AppId == appId))
        {
            removed.Add((appId, name));
        }

        Change();
    }

    private void Forget(uint appId)
    {
        added.RemoveAll(x => x.AppId == appId);
        removed.RemoveAll(x => x.AppId == appId);
        Change();
    }

    private void Refresh()
    {
        Added = [.. added.Select(x => new SeedGame(x.AppId, x.Name, () => Forget(x.AppId)))];
        Removed = [.. removed.Select(x => new SeedGame(x.AppId, x.Name, () => Forget(x.AppId)))];
        OnPropertyChanged(nameof(HasAdded));
        OnPropertyChanged(nameof(HasRemoved));
        OnPropertyChanged(nameof(IsDefault));
        OnPropertyChanged(nameof(Summary));
        ZeroCommand.NotifyCanExecuteChanged();
        FindMatches();
    }

    private void FindMatches()
    {
        string term = Search.Trim();
        Matches = term.Length == 0
            ? []
            : [.. host.FindGames(term, matchLimit).Select(x => new SeedMatch(
                x.AppId, x.Name, added.Any(y => y.AppId == x.AppId), removed.Any(y => y.AppId == x.AppId), () => Add(x.AppId, x.Name), () => Remove(x.AppId, x.Name)))];
    }
}
