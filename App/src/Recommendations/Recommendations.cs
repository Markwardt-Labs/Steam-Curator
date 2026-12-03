namespace Markwardt.SteamCurator;

/// <summary>The state of the recommendation screen.</summary>
internal interface IRecommendations : INotifyPropertyChanged
{
    /// <summary>Gets the cards of the shown page of suggestions.</summary>
    ICardPage Page { get; }

    /// <summary>Gets which page of the suggestions is shown.</summary>
    IPager Pager { get; }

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

    /// <summary>Gets the command that searches with the present filters.</summary>
    IAsyncRelayCommand FindCommand { get; }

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
    private readonly string introduction = "Set any filters, then press Find recommendations to see unappraised games like the ones you appraised highest.";
    private IReadOnlyList<Recommendation> ranked = [];
    private CancellationTokenSource search = new();
    private int seen;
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
        Page = new CardPage(store, images);
        Pager = new Pager(Turn);
        Message = introduction;
        FindCommand = new AsyncRelayCommand(Find, () => host.CanRecommend);
    }

    /// <inheritdoc />
    public ICardPage Page { get; }

    /// <inheritdoc />
    public IPager Pager { get; }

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
    public IAsyncRelayCommand FindCommand { get; }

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
        seen = 0;
        Page.Reset();
        Pager.Show(0, 0);
        Status = string.Empty;
        Message = string.Empty;
        Summary = string.Empty;
        ErrorMessage = null;
        IsStale = false;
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
            // Taken now, as the other filters are, and for the suggestions only: it says nothing about what the user likes.
            Func<GameOwnership, bool> passes = host.Ownership.Snapshot();
            bool IsLeftOut(uint appId)
                => host.IsExcluded(appId) || !passes(host.OwnershipOf(appId));

            RecommendationResult result = await recommender.Recommend(appraised, host, host.NameFilter.Trim(), IsLeftOut, host.Country, progress, cancellation);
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
                Turn(0);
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

    private void Turn(int page)
    {
        // Games appraised or ignored since the search are no longer suggestions. Pages already seen are left as they were.
        ranked = [.. ranked.Take(seen), .. ranked.Skip(seen).Where(x => !host.IsExcluded(x.Game.AppId))];
        Pager.Show(page, ranked.Count);
        seen = Math.Max(seen, Math.Min(ranked.Count, (Pager.Page + 1) * Pager.PageSize));

        List<(IGameEntry Entry, string Note)> games = [];
        foreach (Recommendation recommendation in ranked.Skip(Pager.Page * Pager.PageSize).Take(Pager.PageSize))
        {
            IGameEntry entry = host.Entry(recommendation.Game.AppId);
            entry.Info = recommendation.Game;
            games.Add((entry, Note(recommendation.SimilarTo)));
        }

        Page.Show(games, host.Country, true);
        Summary = string.Create(CultureInfo.InvariantCulture, $"{ranked.Count:N0} {(ranked.Count == 1 ? "suggestion" : "suggestions")}");
    }

    private string Note(IReadOnlyList<string> similarTo)
        => similarTo.Count switch
        {
            0 => string.Empty,
            1 => $"Similar to {similarTo[0]}",
            _ => $"Similar to {similarTo[0]} and {similarTo.Count - 1} more"
        };
}
