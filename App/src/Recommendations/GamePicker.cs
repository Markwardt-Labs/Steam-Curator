namespace Markwardt.SteamCurator;

/// <summary>A list of games the user picks by searching for them by name.</summary>
internal interface IGamePicker : INotifyPropertyChanged
{
    /// <summary>Gets the games picked.</summary>
    IReadOnlyList<ISeedGame> Games { get; }

    /// <summary>Gets whether any game is picked.</summary>
    bool HasGames { get; }

    /// <summary>Gets or sets the text games are searched for by.</summary>
    string Search { get; set; }

    /// <summary>Gets the games found by <see cref="Search"/>, to pick.</summary>
    IReadOnlyList<ISeedMatch> Matches { get; }

    /// <summary>Gets the games picked, as a seed keeps them.</summary>
    IReadOnlyList<NamedGame> Picked { get; }

    /// <summary>Picks a game, as the user does.</summary>
    /// <param name="game">The game.</param>
    void Add(NamedGame game);

    /// <summary>Drops a game if it is picked, without telling of it as the user's doing.</summary>
    /// <param name="appId">The game.</param>
    void Drop(uint appId);

    /// <summary>Replaces the games picked and clears the search, without telling of it as the user's doing.</summary>
    /// <param name="games">The games.</param>
    void Set(IReadOnlyList<NamedGame> games);
}

/// <inheritdoc cref="IGamePicker" />
internal sealed partial class GamePicker : ObservableObject, IGamePicker
{
    private readonly IRecommendationHost host;
    private readonly Action<NamedGame> added;
    private readonly Action forgotten;
    private readonly int matchLimit = 8;
    private readonly List<NamedGame> picked = [];

    /// <summary>Initializes a new instance of the <see cref="GamePicker"/> class.</summary>
    /// <param name="host">The library, which knows the games to search among.</param>
    /// <param name="added">Told of each game the user picks.</param>
    /// <param name="forgotten">Told when the user takes a game back out.</param>
    public GamePicker(IRecommendationHost host, Action<NamedGame> added, Action forgotten)
    {
        this.host = host;
        this.added = added;
        this.forgotten = forgotten;
    }

    /// <inheritdoc />
    [ObservableProperty]
    public partial IReadOnlyList<ISeedGame> Games { get; private set; } = [];

    /// <inheritdoc />
    public bool HasGames => picked.Count > 0;

    /// <inheritdoc />
    [ObservableProperty]
    public partial string Search { get; set; } = string.Empty;

    /// <inheritdoc />
    [ObservableProperty]
    public partial IReadOnlyList<ISeedMatch> Matches { get; private set; } = [];

    /// <inheritdoc />
    public IReadOnlyList<NamedGame> Picked => picked.ToList();

    /// <inheritdoc />
    public void Add(NamedGame game)
    {
        if (picked.Any(x => x.AppId == game.AppId))
        {
            return;
        }

        picked.Add(game);
        Refresh();
        added(game);
    }

    /// <inheritdoc />
    public void Drop(uint appId)
    {
        if (picked.RemoveAll(x => x.AppId == appId) > 0)
        {
            Refresh();
        }
    }

    /// <inheritdoc />
    public void Set(IReadOnlyList<NamedGame> games)
    {
        picked.Clear();
        picked.AddRange(games.DistinctBy(x => x.AppId));
        Search = string.Empty;
        Refresh();
    }

    partial void OnSearchChanged(string value)
        => FindMatches();

    private void Forget(uint appId)
    {
        Drop(appId);
        forgotten();
    }

    private void Refresh()
    {
        Games = [.. picked.Select(x => new SeedGame(x.AppId, x.Name, () => Forget(x.AppId)))];
        OnPropertyChanged(nameof(HasGames));
        FindMatches();
    }

    private void FindMatches()
    {
        string term = Search.Trim();
        Matches = term.Length == 0
            ? []
            : [.. host.FindGames(term, matchLimit).Select(x => new SeedMatch(
                x.AppId, x.Name, picked.Any(y => y.AppId == x.AppId), () => Add(new() { AppId = x.AppId, Name = x.Name })))];
    }
}
