namespace Markwardt.SteamCurator;

/// <summary>The state of the recommendation screen.</summary>
internal interface IRecommendations : INotifyPropertyChanged
{
    /// <summary>Gets the filters that apply to every seed group.</summary>
    IRecommendationFilters Filters { get; }

    /// <summary>Gets the seed: how the suggestions are found.</summary>
    IRecommendationSeeds Seeds { get; }

    /// <summary>Gets the account's saved seeds, and which of them is selected.</summary>
    INamedSettings SavedSeeds { get; }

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

    /// <summary>Gets whether the seed has changed since the search.</summary>
    bool IsStale { get; }

    /// <summary>Gets whether a search has been started and its results not cleared.</summary>
    bool HasSearched { get; }

    /// <summary>Gets the command that searches with the present seed.</summary>
    IAsyncRelayCommand FindCommand { get; }

    /// <summary>Gets the command that abandons any search and forgets the suggestions, leaving the seed as it is.</summary>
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

    /// <summary>Abandons any search and forgets the suggestions, the seed and the account's saved seeds.</summary>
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

    // The suggestions are looked further from once, after the first games suggested are described.
    private bool isWidened;
    private bool isWidening;
    private CancellationTokenSource search = new();
    private int seen;

    // The groups and the seed the suggestions were found by, which a game can then be rejected from.
    private IReadOnlyList<ISeedGroup> runGroups = [];
    private string runSeed = string.Empty;
    private readonly IRelayCommand<IGameEntry> lessCommand;

    /// <summary>Initializes a new instance of the <see cref="Recommendations"/> class.</summary>
    /// <param name="host">The library the screen is part of.</param>
    /// <param name="recommender">Finds the suggestions.</param>
    /// <param name="store">Reads what the grid shows.</param>
    /// <param name="images">Downloads pictures.</param>
    /// <param name="descriptors">Describes games, by which the suggestions are ordered.</param>
    /// <param name="seedStore">Keeps the saved seeds.</param>
    /// <param name="cache">Keeps what the grid shows between runs.</param>
    /// <param name="sizes">Gives the games shown their sizes.</param>
    public Recommendations(IRecommendationHost host, IRecommender recommender, ISteamStore store, IImageLoader images, ICardCache cache, IDescriptorService descriptors, IGameSizes sizes, ISeedStore seedStore)
    {
        this.host = host;
        this.recommender = recommender;
        this.descriptors = descriptors;
        suggestions = new DescriptorSuggestions(descriptors, new DescriptorRanker(), new ReviewReception());
        descriptors.Changed += Follow;
        descriptors.Described += OnDescribed;
        UpdateOrderCommand = new AsyncRelayCommand(UpdateOrder);
        Seeds = new RecommendationSeeds(host);
        SavedSeeds = new NamedSettings<SeedSetup>(new SeedKeeper(Seeds, seedStore));
        lessCommand = new RelayCommand<IGameEntry>(LessLike, CanLessLike);
        Seeds.Changed += () =>
        {
            IsStale = HasSearched;
            SavedSeeds.Reconsider();
            lessCommand.NotifyCanExecuteChanged();
        };
        SavedSeeds.PropertyChanged += (_, args) =>
        {
            if (args.PropertyName == nameof(INamedSettings.Name))
            {
                lessCommand.NotifyCanExecuteChanged();
            }
        };
        Page = new CardPage(store, images, cache, sizes) { LessCommand = lessCommand };
        Page.Rows.Refitted += () => Show(false);
        Page.Rows.EndReached += More;
        FindCommand = new AsyncRelayCommand(Find, () => host.CanRecommend);
        ClearCommand = new RelayCommand(ClearResults);
    }

    /// <inheritdoc />
    public IRecommendationFilters Filters => Seeds.Filters;

    /// <inheritdoc />
    public IRecommendationSeeds Seeds { get; }

    /// <inheritdoc />
    public INamedSettings SavedSeeds { get; }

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
        Seeds.Reset();
        SavedSeeds.Reset();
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
        isWidened = false;
        isWidening = false;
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
            runGroups = Seeds.Groups;
            runSeed = SavedSeeds.Name;
            Progress<string> progress = new(stage =>
            {
                if (!cancellation.IsCancellationRequested && IsSearching)
                {
                    Status = stage;
                }
            });
            RecommendationResult result = await recommender.Recommend(
                appraised, host.GetDismissed(), host.GetTracked(), Seeds.Plan(host.Entry), descriptors.Tree, descriptors.Descriptions, host.IsExcluded, host.Country, progress, cancellation);
            cancellation.ThrowIfCancellationRequested();
            Status = "Ordering by descriptors...";
            ranked = await Arrange(result, false, cancellation);
            cancellation.ThrowIfCancellationRequested();
            last = result;
            shownOrder = Foremost(ranked);
            lessCommand.NotifyCanExecuteChanged();
            ErrorMessage = result.Problem;
            if (result.Seeds.Count == 0)
            {
                Message = "No group has a game to go by.";
            }
            else if (ranked.Count == 0)
            {
                Message = "No similar games pass these filters.";
            }
            else
            {
                Show(true);
            }

            if (result.Seeds.Count > 0)
            {
                await Describe(result, cancellation);

                // With nothing to wait for, the games that could not be described are known to go last.
                if (!cancellation.IsCancellationRequested && !IsWaiting(result))
                {
                    // Not the result as it was found, as games may have been rejected since.
                    ranked = await Arrange(last!, true, cancellation);
                    cancellation.ThrowIfCancellationRequested();
                    shownOrder = Foremost(ranked);
                    seen = 0;
                    Show(true);
                }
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
        if (!cancellation.IsCancellationRequested)
        {
            Follow();
        }
    }

    // Only while the seed the suggestions were found by is the one in hand, and still has the group.
    private bool CanLessLike(IGameEntry? entry)
        => entry is not null && last is not null && SavedSeeds.Name == runSeed
            && ranked.FirstOrDefault(x => x.Game.AppId == entry.AppId) is Recommendation found && Seeds.Groups.Contains(runGroups[found.Group]);

    // Takes the game off the screen at once, and offers the order that being less like it gives.
    private void LessLike(IGameEntry? entry)
    {
        if (!CanLessLike(entry) || last is null)
        {
            return;
        }

        uint appId = entry!.AppId;
        Recommendation rejected = ranked.First(x => x.Game.AppId == appId);
        runGroups[rejected.Group].Reject(new NamedGame { AppId = appId, Name = entry.Name });
        SavedSeeds.Reconsider();
        last = last with
        {
            Groups = last.Groups
                .Select((x, i) => i == rejected.Group ? x with { Rejected = [.. x.Rejected, new RejectedGame(appId, rejected.Game.TagIds)] } : x)
                .ToList()
        };

        int place = ranked.TakeWhile(x => x.Game.AppId != appId).Count();
        seen -= place < seen ? 1 : 0;
        ranked = ranked.Where(x => x.Game.AppId != appId).ToList();
        newOrder = newOrder.Where(x => x.Game.AppId != appId).ToList();
        shownOrder = Foremost(ranked);
        if (ranked.Count == 0)
        {
            Page.Reset();
            Message = "No similar games pass these filters.";
        }
        else
        {
            Show(false);
        }

        isArrangeAsked = true;
        _ = DescribeRejected(appId, search.Token);
    }

    // It must be described to say what sets it apart, which a suggestion past the first few hundred may not have been.
    private async Task DescribeRejected(uint appId, CancellationToken cancellation = default)
    {
        wanted = [.. wanted.Append(appId).Distinct()];
        try
        {
            await descriptors.Want([appId], QueuePriority.Results, cancellation);
        }
        catch (OperationCanceledException) when (cancellation.IsCancellationRequested)
        {
            return;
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

    private async Task<IReadOnlyList<Recommendation>> Arrange(RecommendationResult result, bool isSettled, CancellationToken cancellation = default)
    {
        try
        {
            return await suggestions.Arrange(result, host.IsExcluded, isSettled, cancellation);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or InvalidDataException)
        {
            ErrorMessage = $"The suggestions are not ordered by descriptors. {exception.Message}";
            return suggestions.Interleave(result);
        }
    }

    private bool IsWaiting(RecommendationResult result)
        => descriptors.Pending(wanted) > 0 || result.Groups.Any(x => x.Added.Count > 0 && descriptors.IsExpanding(x.Added));

    private List<uint> Foremost(IReadOnlyList<Recommendation> games)
        => games.Take(compared).Select(x => x.Game.AppId).ToList();

    private async Task Describe(RecommendationResult result, CancellationToken cancellation = default)
    {
        wanted = suggestions.Wanted(result);
        foreach (IReadOnlyList<uint> added in result.Groups.Select(x => x.Added).Where(x => x.Count > 0))
        {
            descriptors.Expand(added);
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

        bool hasTree = descriptors.Tree.Descriptors.Count > 0;
        bool isWidenDue = !isWidened && !IsSearching && !IsWaiting(last) && hasTree && descriptors.Settings.IsAllowed && descriptors.Problem is null;
        if (isWidenDue)
        {
            // What the first games give is offered at once, without waiting for what more is found.
            IsDescribing = false;
            Offer();
            isWidened = true;
            isWidening = true;
            DescribingCount = 0;
        }

        int pending = descriptors.Pending(wanted);
        bool isExpanding = last.Groups.Any(x => x.Added.Count > 0 && descriptors.IsExpanding(x.Added));
        bool isWaiting = pending > 0 || isExpanding || isWidening;
        DescribingCount = Math.Max(DescribingCount, pending);
        DescribedCount = DescribingCount - pending;
        IsDescribing = isWaiting && hasTree && descriptors.Settings.IsAllowed && descriptors.Problem is null;
        DescribingText = !isWaiting ? string.Empty
            : isWidening ? "Finding more games like the best matches..."
            : !hasTree ? "Create a descriptor tree under Taste to order these by descriptors."
            : !descriptors.Settings.IsAllowed ? $"{pending} games are waiting to be described. Describing can be allowed under Taste."
            : descriptors.Problem is string problem ? $"Describing is paused. {problem}"
            : isExpanding ? "Adding descriptors for your added games..."
            : $"Describing {DescribedCount} of {DescribingCount} games...";
        Offer();
        if (isWidenDue)
        {
            _ = Widen(search.Token);
        }
    }

    // Looks further from the games that match each group best, and has what that finds described as well.
    private async Task Widen(CancellationToken cancellation = default)
    {
        RecommendationResult first = last!;
        try
        {
            IReadOnlyList<IReadOnlyList<uint>> matches = await suggestions.Best(first, host.IsExcluded, cancellation);
            cancellation.ThrowIfCancellationRequested();
            IReadOnlyList<IReadOnlyList<Recommendation>> more = matches.All(x => x.Count == 0)
                ? []
                : await recommender.Widen(first, matches, host.IsExcluded, host.Country, cancellation);
            cancellation.ThrowIfCancellationRequested();
            if (more.Any(x => x.Count > 0))
            {
                // Added to the suggestions as they are by now, as games may have been rejected meanwhile.
                last = last! with { Groups = last.Groups.Select((x, i) => x with { Games = [.. x.Games, .. more[i]] }).ToList() };
                List<uint> added = suggestions.Wanted(last).Except(wanted).ToList();
                wanted = [.. wanted, .. added];
                isArrangeAsked = true;
                await descriptors.Want(added, QueuePriority.Results, cancellation);
            }
        }
        catch (OperationCanceledException) when (cancellation.IsCancellationRequested)
        {
            return;
        }
        catch (Exception exception)
        {
            // Nothing waits on this, so a failure would otherwise go unseen.
            if (!cancellation.IsCancellationRequested)
            {
                ErrorMessage = $"No more games could be looked for. {exception.Message}";
            }
        }

        if (!cancellation.IsCancellationRequested)
        {
            isWidening = false;
            Follow();
        }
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
        // While games are still being described the order would change under the user's hands again and again. Once the first
        // games are, the order they give stands while what more was found is described.
        if (IsDescribing || !isArrangeAsked || isArranging)
        {
            if (IsDescribing && !isWidened)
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
                IReadOnlyList<Recommendation> arranged = await Arrange(result, !IsWaiting(result), cancellation);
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
            0 => recommendation.IsFromDescriptors ? "Matches by descriptors" : string.Empty,
            1 => $"Similar to {recommendation.SimilarTo[0]}",
            _ => $"Similar to {recommendation.SimilarTo[0]} and {recommendation.SimilarTo.Count - 1} more"
        };
}
