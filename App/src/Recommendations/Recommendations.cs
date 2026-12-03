namespace Markwardt.SteamCurator;

/// <summary>The state of the recommendation screen.</summary>
internal interface IRecommendations : INotifyPropertyChanged
{
    /// <summary>Gets the suggestions shown.</summary>
    ObservableCollection<IRecommendationCard> Cards { get; }

    /// <summary>Gets whether a search is under way.</summary>
    bool IsSearching { get; }

    /// <summary>Gets what the search is doing.</summary>
    string Status { get; }

    /// <summary>Gets what to tell the user in place of suggestions.</summary>
    string Message { get; }

    /// <summary>Gets a count of the shown suggestions.</summary>
    string Summary { get; }

    /// <summary>Gets what last went wrong.</summary>
    string? ErrorMessage { get; }

    /// <summary>Gets whether the filters have changed since the search.</summary>
    bool IsStale { get; }

    /// <summary>Gets whether there are further suggestions to show.</summary>
    bool CanLoadMore { get; }

    /// <summary>Gets the latest downloading of pictures, completed when none is under way.</summary>
    Task LoadingPictures { get; }

    /// <summary>Gets the command that searches with the present filters.</summary>
    IAsyncRelayCommand FindCommand { get; }

    /// <summary>Gets the command that shows further suggestions.</summary>
    IAsyncRelayCommand LoadMoreCommand { get; }

    /// <summary>Notes that the filters have changed.</summary>
    void MarkStale();

    /// <summary>Rereads whether a search can be started.</summary>
    void Reconsider();

    /// <summary>Abandons any search and forgets the suggestions.</summary>
    void Reset();
}

/// <inheritdoc cref="IRecommendations" />
internal sealed partial class Recommendations : ObservableObject, IRecommendations
{
    private readonly IRecommendationHost host;
    private readonly IRecommender recommender;
    private readonly ISteamStore store;
    private readonly IImageLoader images;
    private readonly int pageSize = 24;
    private readonly string introduction = "Set any filters, then press Find recommendations to see unappraised games like the ones you appraised highest.";
    private IReadOnlyList<Recommendation> ranked = [];
    private CancellationTokenSource search = new();
    private int next;
    private bool hasSearched;

    /// <summary>Initializes a new instance of the <see cref="Recommendations"/> class.</summary>
    /// <param name="host">The library the screen is part of.</param>
    /// <param name="recommender">Finds the suggestions.</param>
    /// <param name="store">Reads what the grid shows.</param>
    /// <param name="images">Downloads pictures.</param>
    public Recommendations(IRecommendationHost host, IRecommender recommender, ISteamStore store, IImageLoader images)
    {
        this.host = host;
        this.recommender = recommender;
        this.store = store;
        this.images = images;
        Message = introduction;
        FindCommand = new AsyncRelayCommand(Find, () => host.CanRecommend);
        LoadMoreCommand = new AsyncRelayCommand(LoadMore);
    }

    /// <inheritdoc />
    public ObservableCollection<IRecommendationCard> Cards { get; } = [];

    /// <inheritdoc />
    [ObservableProperty]
    public partial bool IsSearching { get; private set; }

    /// <inheritdoc />
    [ObservableProperty]
    public partial string Status { get; private set; } = string.Empty;

    /// <inheritdoc />
    [ObservableProperty]
    public partial string Message { get; private set; }

    /// <inheritdoc />
    [ObservableProperty]
    public partial string Summary { get; private set; } = string.Empty;

    /// <inheritdoc />
    [ObservableProperty]
    public partial string? ErrorMessage { get; private set; }

    /// <inheritdoc />
    [ObservableProperty]
    public partial bool IsStale { get; private set; }

    /// <inheritdoc />
    [ObservableProperty]
    public partial bool CanLoadMore { get; private set; }

    /// <inheritdoc />
    public Task LoadingPictures { get; private set; } = Task.CompletedTask;

    /// <inheritdoc />
    public IAsyncRelayCommand FindCommand { get; }

    /// <inheritdoc />
    public IAsyncRelayCommand LoadMoreCommand { get; }

    /// <inheritdoc />
    public void MarkStale()
        => IsStale = hasSearched;

    /// <inheritdoc />
    public void Reconsider()
        => FindCommand.NotifyCanExecuteChanged();

    /// <inheritdoc />
    public void Reset()
    {
        Clear();
        hasSearched = false;
        IsSearching = false;
        Message = introduction;
        Reconsider();
    }

    private void Clear()
    {
        search.Cancel();
        search = new();
        ranked = [];
        next = 0;
        Cards.Clear();
        Status = string.Empty;
        Message = string.Empty;
        Summary = string.Empty;
        ErrorMessage = null;
        IsStale = false;
        CanLoadMore = false;
    }

    private async Task Find()
    {
        Clear();
        CancellationToken cancellation = search.Token;
        hasSearched = true;
        IsSearching = true;
        Status = "Reading your appraisals...";
        try
        {
            IReadOnlyList<IGameEntry> appraised = await host.GetAppraised(cancellation);
            Progress<string> progress = new(stage =>
            {
                if (!cancellation.IsCancellationRequested && IsSearching)
                {
                    Status = stage;
                }
            });
            RecommendationResult result = await recommender.Recommend(appraised, host.Tags, host.NameFilter.Trim(), host.IsExcluded, host.Country, progress, cancellation);
            cancellation.ThrowIfCancellationRequested();
            ranked = result.Games;
            ErrorMessage = result.Problem;
            if (result.SeedCount == 0)
            {
                Message = "No game you appraised Like, Love or Favorite passes these filters. Appraise some games, or loosen the filters.";
            }
            else if (ranked.Count == 0)
            {
                Message = "No unappraised game similar to your highest appraised ones passes these filters.";
            }
            else
            {
                Status = "Loading the suggestions...";
                await ShowPage(cancellation);
            }
        }
        catch (OperationCanceledException) when (cancellation.IsCancellationRequested)
        {
            return;
        }
        catch (SteamStoreException exception)
        {
            ErrorMessage = exception.Message;
        }
        catch (Exception exception)
        {
            // The last line of defense: anything else would otherwise end the process.
            ErrorMessage = $"Unexpected error: {exception.Message}";
        }

        IsSearching = false;
        Status = string.Empty;
    }

    private async Task LoadMore()
    {
        CancellationToken cancellation = search.Token;
        ErrorMessage = null;
        try
        {
            await ShowPage(cancellation);
        }
        catch (OperationCanceledException) when (cancellation.IsCancellationRequested)
        {
        }
        catch (SteamStoreException exception)
        {
            ErrorMessage = exception.Message;
        }
    }

    private async Task ShowPage(CancellationToken cancellation = default)
    {
        // Games appraised or ignored since the search are no longer suggestions.
        List<Recommendation> page = ranked.Skip(next).Where(x => !host.IsExcluded(x.Game.AppId)).Take(pageSize).ToList();

        // Left able to try again if the read fails.
        CanLoadMore = true;
        Dictionary<uint, StoreGameDetails> details = (await store.GetCards(page.Select(x => x.Game.AppId).ToList(), host.Country, cancellation))
            .ToDictionary(x => x.Game.AppId);
        cancellation.ThrowIfCancellationRequested();

        List<IRecommendationCard> added = [];
        foreach (Recommendation recommendation in page)
        {
            if (details.TryGetValue(recommendation.Game.AppId, out StoreGameDetails? game))
            {
                IGameEntry entry = host.Entry(game.Game.AppId);
                entry.Info = game.Game;
                RecommendationCard card = new(entry, game, recommendation.SimilarTo, host.Tags, images);
                added.Add(card);
                Cards.Add(card);
            }
        }

        next = page.Count > 0 ? ranked.ToList().IndexOf(page[^1]) + 1 : ranked.Count;
        CanLoadMore = next < ranked.Count;
        Summary = string.Create(CultureInfo.InvariantCulture, $"{Cards.Count:N0} shown of {ranked.Count:N0} suggestions");
        LoadingPictures = Task.WhenAll(added.Select(x => x.LoadPictures(cancellation)).Prepend(LoadingPictures));
    }
}
