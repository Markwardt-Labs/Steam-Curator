namespace Markwardt.SteamCurator;

/// <summary>The state of the recommendation screen.</summary>
internal interface IRecommendations : INotifyPropertyChanged
{
    /// <summary>Gets what the suggestions are filtered by.</summary>
    IRecommendationFilters Filters { get; }

    /// <summary>Gets which games the suggestions are drawn from.</summary>
    IRecommendationSeeds Seeds { get; }

    /// <summary>Gets what the user's games say about the tags they like, and the tags the user pinned.</summary>
    IRecommendationTaste Taste { get; }

    /// <summary>Gets the cards of the loaded suggestions.</summary>
    ICardPage Page { get; }

    /// <summary>Gets whether a search is under way.</summary>
    bool IsSearching { get; }

    /// <summary>Gets what the search is doing.</summary>
    string Status { get; }

    /// <summary>Gets what to tell the user in place of suggestions.</summary>
    string Message { get; }

    /// <summary>Gets what last went wrong.</summary>
    string? ErrorMessage { get; }

    /// <summary>Gets whether the filters, the seeds or the pinned tags have changed since the search.</summary>
    bool IsStale { get; }

    /// <summary>Gets whether a search has been started and its results not cleared.</summary>
    bool HasSearched { get; }

    /// <summary>Gets the command that searches with the present filters.</summary>
    IAsyncRelayCommand FindCommand { get; }

    /// <summary>Gets the command that abandons any search and forgets the suggestions, leaving the filters, the seeds and the pinned tags as they are.</summary>
    IRelayCommand ClearCommand { get; }

    /// <summary>Rereads whether a search can be started.</summary>
    void Reconsider();

    /// <summary>Abandons any search, forgets the suggestions and clears the filters, the seeds and the pinned tags.</summary>
    void Reset();
}

/// <inheritdoc cref="IRecommendations" />
internal sealed partial class Recommendations : ObservableObject, IRecommendations
{
    private readonly IRecommendationHost host;
    private readonly IRecommender recommender;
    private IReadOnlyList<Recommendation> ranked = [];
    private CancellationTokenSource search = new();
    private int seen;

    /// <summary>Initializes a new instance of the <see cref="Recommendations"/> class.</summary>
    /// <param name="host">The library the screen is part of.</param>
    /// <param name="recommender">Finds the suggestions.</param>
    /// <param name="store">Reads what the grid shows.</param>
    /// <param name="images">Downloads pictures.</param>
    /// <param name="cache">Keeps what the grid shows between runs.</param>
    public Recommendations(IRecommendationHost host, IRecommender recommender, ISteamStore store, IImageLoader images, ICardCache cache)
    {
        this.host = host;
        this.recommender = recommender;
        Seeds = new RecommendationSeeds(host);
        Taste = new RecommendationTaste();
        Filters.Changed += () => IsStale = HasSearched;
        Seeds.Changed += () => IsStale = HasSearched;
        Taste.Changed += () => IsStale = HasSearched;
        Page = new CardPage(store, images, cache);
        Page.Rows.Refitted += () => Show(false);
        Page.Rows.EndReached += More;
        FindCommand = new AsyncRelayCommand(Find, () => host.CanRecommend);
        ClearCommand = new RelayCommand(ClearResults);
    }

    /// <inheritdoc />
    public IRecommendationFilters Filters { get; } = new RecommendationFilters();

    /// <inheritdoc />
    public IRecommendationSeeds Seeds { get; }

    /// <inheritdoc />
    public IRecommendationTaste Taste { get; }

    /// <inheritdoc />
    public ICardPage Page { get; }

    /// <inheritdoc />
    [ObservableProperty]
    public partial bool IsSearching { get; private set; }

    /// <inheritdoc />
    [ObservableProperty]
    public partial string Status { get; private set; } = string.Empty;

    /// <inheritdoc />
    [ObservableProperty]
    public partial string Message { get; private set; } = string.Empty;

    /// <inheritdoc />
    [ObservableProperty]
    public partial string? ErrorMessage { get; private set; }

    /// <inheritdoc />
    [ObservableProperty]
    public partial bool IsStale { get; private set; }

    /// <inheritdoc />
    [ObservableProperty]
    public partial bool HasSearched { get; private set; }

    /// <inheritdoc />
    public IAsyncRelayCommand FindCommand { get; }

    /// <inheritdoc />
    public IRelayCommand ClearCommand { get; }

    /// <inheritdoc />
    public void Reconsider()
        => FindCommand.NotifyCanExecuteChanged();

    /// <inheritdoc />
    public void Reset()
    {
        Clear();
        Filters.Reset();
        Seeds.Reset();
        Taste.Reset();
        HasSearched = false;
        IsSearching = false;
        Reconsider();
    }

    private void ClearResults()
    {
        Clear();
        HasSearched = false;
        IsSearching = false;
    }

    private void Clear()
    {
        search.Cancel();
        search = new();
        ranked = [];
        seen = 0;
        Page.Reset();
        Status = string.Empty;
        Message = string.Empty;
        ErrorMessage = null;
        IsStale = false;
    }

    private async Task Find()
    {
        Clear();
        CancellationToken cancellation = search.Token;
        HasSearched = true;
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
            RecommendationResult result = await recommender.Recommend(appraised, host.GetDismissed(), host.GetTracked(), Filters, host.IsExcluded, host.Country, Seeds.Choose(host.Entry), Taste.Pins, progress, cancellation);
            cancellation.ThrowIfCancellationRequested();
            ranked = result.Games;
            Taste.Learn(result.LikedTags, result.DislikedTags);
            ErrorMessage = result.Problem;
            if (result.SeedCount == 0)
            {
                Message = Seeds.IsDefault
                    ? "No game appraised Like or higher, and no tracked game, passes these filters."
                    : "These seeds leave no game to draw from. Raise a count or add a game under Seeds.";
            }
            else if (ranked.Count == 0)
            {
                Message = "No similar games pass these filters.";
            }
            else
            {
                Show(true);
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

    private void More()
    {
        if (ranked.Count > Page.Rows.Count)
        {
            Page.Rows.Extend();
            Show(false);
        }
    }

    private void Show(bool isReplaced)
    {
        if (ranked.Count == 0)
        {
            return;
        }

        // Games appraised or ignored since the search are no longer suggestions. Those already shown are left as they were.
        ranked = [.. ranked.Take(seen), .. ranked.Skip(seen).Where(x => !host.IsExcluded(x.Game.AppId))];
        seen = Math.Max(seen, Math.Min(ranked.Count, Page.Rows.Count));

        List<(IGameEntry Entry, string Note)> games = [];
        foreach (Recommendation recommendation in ranked.Take(Page.Rows.Count))
        {
            IGameEntry entry = host.Entry(recommendation.Game.AppId);
            entry.Info = recommendation.Game;
            games.Add((entry, Note(recommendation)));
        }

        Page.Show(games, host.Country, isReplaced);
    }

    private string Note(Recommendation recommendation)
        => recommendation.SimilarTo.Count switch
        {
            0 => recommendation.IsFromTags ? "Has tags you like" : string.Empty,
            1 => $"Similar to {recommendation.SimilarTo[0]}",
            _ => $"Similar to {recommendation.SimilarTo[0]} and {recommendation.SimilarTo.Count - 1} more"
        };
}
