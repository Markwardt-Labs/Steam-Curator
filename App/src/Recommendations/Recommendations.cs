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

    /// <summary>Gets whether games are being described for the suggestions shown.</summary>
    bool IsDescribing { get; }

    /// <summary>Gets what is to be said of describing the games suggested, or nothing.</summary>
    string DescribingText { get; }

    /// <summary>Gets how many of the games wanted for these suggestions have been dealt with.</summary>
    int DescribedCount { get; }

    /// <summary>Gets how many games were waiting to be described for these suggestions.</summary>
    int DescribingCount { get; }

    /// <summary>Gets whether what has been described since would order the suggestions differently.</summary>
    bool CanUpdateOrder { get; }

    /// <summary>Gets the command that orders the suggestions anew by what is now known.</summary>
    IAsyncRelayCommand UpdateOrderCommand { get; }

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
    private readonly IDescriptorService descriptors;
    private readonly IDescriptorSuggestions suggestions;

    // As many of the first suggestions as are compared to tell whether a new order is worth offering.
    private readonly int compared = 40;
    private IReadOnlyList<Recommendation> ranked = [];
    private IReadOnlyList<Recommendation> newOrder = [];
    private RecommendationResult? last;
    private IReadOnlyList<uint> wanted = [];
    private IReadOnlyList<uint> shownOrder = [];
    private bool isArranging;
    private bool isArrangeAsked;
    private CancellationTokenSource search = new();
    private int seen;

    /// <summary>Initializes a new instance of the <see cref="Recommendations"/> class.</summary>
    /// <param name="host">The library the screen is part of.</param>
    /// <param name="recommender">Finds the suggestions.</param>
    /// <param name="store">Reads what the grid shows.</param>
    /// <param name="images">Downloads pictures.</param>
    /// <param name="descriptors">Describes games, by which the suggestions are ordered.</param>
    /// <param name="cache">Keeps what the grid shows between runs.</param>
    /// <param name="sizes">Gives the games shown their sizes.</param>
    public Recommendations(IRecommendationHost host, IRecommender recommender, ISteamStore store, IImageLoader images, ICardCache cache, IDescriptorService descriptors, IGameSizes sizes)
    {
        this.host = host;
        this.recommender = recommender;
        this.descriptors = descriptors;
        suggestions = new DescriptorSuggestions(descriptors, new DescriptorRanker(), new ReviewReception());
        descriptors.Changed += Follow;
        descriptors.Described += OnDescribed;
        UpdateOrderCommand = new AsyncRelayCommand(UpdateOrder);
        Seeds = new RecommendationSeeds(host);
        Taste = new RecommendationTaste();
        Filters.Changed += () => IsStale = HasSearched;
        Seeds.Changed += () => IsStale = HasSearched;
        Taste.Changed += () => IsStale = HasSearched;
        Page = new CardPage(store, images, cache, sizes);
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
    public IAsyncRelayCommand UpdateOrderCommand { get; }

    /// <inheritdoc />
    [ObservableProperty]
    public partial bool IsDescribing { get; private set; }

    /// <inheritdoc />
    [ObservableProperty]
    public partial string DescribingText { get; private set; } = string.Empty;

    /// <inheritdoc />
    [ObservableProperty]
    public partial int DescribedCount { get; private set; }

    /// <inheritdoc />
    [ObservableProperty]
    public partial int DescribingCount { get; private set; }

    /// <inheritdoc />
    [ObservableProperty]
    public partial bool CanUpdateOrder { get; private set; }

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
        newOrder = [];
        shownOrder = [];
        wanted = [];
        last = null;
        seen = 0;
        Page.Reset();
        IsDescribing = false;
        DescribingText = string.Empty;
        DescribedCount = 0;
        DescribingCount = 0;
        CanUpdateOrder = false;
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
            Status = "Ordering by descriptors...";
            ranked = await Arrange(result, cancellation);
            cancellation.ThrowIfCancellationRequested();
            last = result;
            shownOrder = Foremost(ranked);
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

            if (result.Games.Count > 0)
            {
                await Describe(result, cancellation);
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

    // What a game must pass to be suggested without the store having listed it as like a seed.
    private bool Passes(StoreGame game)
        => !host.IsExcluded(game.AppId) && Filters.Tags.Matches(game.TagIds) && Filters.Traits.Matches(game.Traits)
            && Filters.Rating.Value.Contains(game.ReviewPercent) && Filters.ReviewCount.Value.Contains(game.ReviewCount)
            && Filters.Release.Value.Contains(game, DateOnly.FromDateTime(DateTime.Now)) && Filters.Price.Value.Contains(game.Price)
            && Filters.Discount.Value.Contains(game.Discount);

    private async Task<IReadOnlyList<Recommendation>> Arrange(RecommendationResult result, CancellationToken cancellation = default)
    {
        IReadOnlyList<Recommendation> arranged = result.Games;
        try
        {
            arranged = await suggestions.Arrange(result, Passes, cancellation);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or InvalidDataException)
        {
            ErrorMessage = $"The suggestions are not ordered by descriptors. {exception.Message}";
        }

        return arranged
            .Where(x => Filters.Descriptors.Matches(descriptors.Descriptions.GetValueOrDefault(x.Game.AppId)?.Present() ?? []))
            .ToList();
    }

    private List<uint> Foremost(IReadOnlyList<Recommendation> games)
        => games.Take(compared).Select(x => x.Game.AppId).ToList();

    private async Task Describe(RecommendationResult result, CancellationToken cancellation = default)
    {
        wanted = suggestions.Wanted(result);
        if (result.PickedSeeds.Count > 0)
        {
            descriptors.Expand(result.PickedSeeds);
        }

        try
        {
            await descriptors.Want(wanted, QueuePriority.Results, cancellation);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or InvalidDataException)
        {
            ErrorMessage = $"The games could not be set to be described. {exception.Message}";
        }

        if (!cancellation.IsCancellationRequested)
        {
            Follow();
        }
    }

    // Says how describing the games of these suggestions is going, and offers a new order once there is nothing more to wait for.
    private void Follow()
    {
        if (last is null)
        {
            return;
        }

        int pending = descriptors.Pending(wanted);
        bool isExpanding = descriptors.IsExpanding(last.PickedSeeds);
        bool isWaiting = pending > 0 || isExpanding;
        DescribingCount = Math.Max(DescribingCount, pending);
        DescribedCount = DescribingCount - pending;
        bool hasTree = descriptors.Tree.Descriptors.Count > 0;
        IsDescribing = isWaiting && hasTree && descriptors.Settings.IsAllowed && descriptors.Problem is null;
        DescribingText = !isWaiting ? string.Empty
            : !hasTree ? "Create a descriptor tree under Taste to order these by descriptors."
            : !descriptors.Settings.IsAllowed ? $"{pending} games are waiting to be described. Describing can be allowed under Taste."
            : descriptors.Problem is string problem ? $"Describing is paused. {problem}"
            : isExpanding ? "Adding descriptors for your seeds..."
            : $"Describing {DescribedCount} of {DescribingCount} games...";
        Offer();
    }

    private void OnDescribed(IReadOnlyList<uint> appIds)
    {
        if (last is null)
        {
            return;
        }

        isArrangeAsked = true;
        Follow();
    }

    private void Offer()
    {
        // While games are still being described the order would change under the user's hands again and again.
        if (IsDescribing || !isArrangeAsked || isArranging)
        {
            if (IsDescribing)
            {
                CanUpdateOrder = false;
            }

            return;
        }

        _ = Rearrange(search.Token);
    }

    private async Task Rearrange(CancellationToken cancellation = default)
    {
        isArranging = true;
        try
        {
            while (isArrangeAsked && last is RecommendationResult result && !cancellation.IsCancellationRequested)
            {
                isArrangeAsked = false;
                IReadOnlyList<Recommendation> arranged = await Arrange(result, cancellation);
                if (!cancellation.IsCancellationRequested)
                {
                    newOrder = arranged;
                    CanUpdateOrder = !Foremost(arranged).SequenceEqual(shownOrder);
                }
            }
        }
        catch (OperationCanceledException) when (cancellation.IsCancellationRequested)
        {
        }
        catch (Exception exception)
        {
            // Nothing waits on this, so a failure would otherwise go unseen.
            ErrorMessage = $"Unexpected error: {exception.Message}";
        }
        finally
        {
            isArranging = false;
        }
    }

    private Task UpdateOrder()
    {
        if (!CanUpdateOrder)
        {
            return Task.CompletedTask;
        }

        ranked = newOrder;
        shownOrder = Foremost(ranked);
        seen = 0;
        CanUpdateOrder = false;
        Message = ranked.Count == 0 ? "No similar games pass these filters." : string.Empty;
        if (ranked.Count == 0)
        {
            Page.Reset();
        }

        Show(true);
        return Task.CompletedTask;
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
            0 => recommendation.IsFromDescriptors ? "Matches by descriptors" : recommendation.IsFromTags ? "Has tags you like" : string.Empty,
            1 => $"Similar to {recommendation.SimilarTo[0]}",
            _ => $"Similar to {recommendation.SimilarTo[0]} and {recommendation.SimilarTo.Count - 1} more"
        };
}
