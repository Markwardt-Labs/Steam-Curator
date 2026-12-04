namespace Markwardt.SteamCurator;

/// <summary>The reviews shown on a game's information screen, a page at a time, and how they are chosen.</summary>
internal interface IGameReviews : INotifyPropertyChanged, IDisposable
{
    /// <summary>Raised when another page than the first has been turned to or back from.</summary>
    event Action? Turned;

    /// <summary>Gets the names of the orders.</summary>
    IReadOnlyList<string> Sorts { get; }

    /// <summary>Gets or sets which of <see cref="Sorts"/> is chosen.</summary>
    int SortIndex { get; set; }

    /// <summary>Gets the names of the verdicts to choose between.</summary>
    IReadOnlyList<string> Kinds { get; }

    /// <summary>Gets or sets which of <see cref="Kinds"/> is chosen.</summary>
    int KindIndex { get; set; }

    /// <summary>Gets the names of the periods of writing.</summary>
    IReadOnlyList<string> Periods { get; }

    /// <summary>Gets or sets which of <see cref="Periods"/> is chosen.</summary>
    int PeriodIndex { get; set; }

    /// <summary>Gets the names of the playtimes at review.</summary>
    IReadOnlyList<string> Playtimes { get; }

    /// <summary>Gets or sets which of <see cref="Playtimes"/> is chosen.</summary>
    int PlaytimeIndex { get; set; }

    /// <summary>Gets the names of the kinds of purchase.</summary>
    IReadOnlyList<string> Purchases { get; }

    /// <summary>Gets or sets which of <see cref="Purchases"/> is chosen.</summary>
    int PurchaseIndex { get; set; }

    /// <summary>Gets the names of the languages.</summary>
    IReadOnlyList<string> Languages { get; }

    /// <summary>Gets or sets which of <see cref="Languages"/> is chosen.</summary>
    int LanguageIndex { get; set; }

    /// <summary>Gets or sets whether only reviewers who played mostly on a Steam Deck are shown.</summary>
    bool IsSteamDeckOnly { get; set; }

    /// <summary>Gets or sets whether reviews from periods of off topic review bombing are shown too.</summary>
    bool IncludesOffTopic { get; set; }

    /// <summary>Gets whether anything but the order differs from how it starts.</summary>
    bool IsFiltered { get; }

    /// <summary>Gets the reviews of the shown page.</summary>
    IReadOnlyList<IReviewItem> Items { get; }

    /// <summary>Gets how many reviews match and what they come to.</summary>
    string Summary { get; }

    /// <summary>Gets whether a page is being read.</summary>
    bool IsLoading { get; }

    /// <summary>Gets whether no review matches.</summary>
    bool IsEmpty { get; }

    /// <summary>Gets why a page could not be read.</summary>
    string? ErrorMessage { get; }

    /// <summary>Gets the turning of the pages.</summary>
    IPager Pager { get; }

    /// <summary>Gets the command that puts the filters back to how they start.</summary>
    IRelayCommand ResetCommand { get; }

    /// <summary>Gets the command that reads again what could not be read.</summary>
    IRelayCommand RetryCommand { get; }

    /// <summary>Reads the first page.</summary>
    /// <param name="cancellation">Abandons this and all later reading.</param>
    /// <returns>A task that completes when the page is shown.</returns>
    Task Load(CancellationToken cancellation = default);
}

/// <inheritdoc cref="IGameReviews" />
internal sealed partial class GameReviews : ObservableObject, IGameReviews
{
    private readonly uint appId;
    private readonly ISteamStore store;
    private readonly IImageLoader images;
    private readonly IVideoPlayer videos;
    private readonly int pageSize = 10;
    private readonly int?[] periodDays = [null, 30, 90, 180, 365];
    private readonly (int? Minimum, int? Maximum)[] playtimeHours = [(null, null), (null, 2), (2, 10), (10, 100), (100, null)];
    private readonly CancellationTokenSource lifetime = new();

    // The pages read so far of what is chosen. Steam only gives the way to a page with the one before it.
    private readonly List<StoreReviewPage> pages = [];
    private CancellationTokenSource request = new();
    private CancellationTokenRegistration abandonment;
    private StoreReviewQuery query;
    private bool isEnded;
    private int wanted;
    private int sortIndex;
    private int kindIndex;
    private int periodIndex;
    private int playtimeIndex;
    private int purchaseIndex;
    private int languageIndex;
    private bool isSteamDeckOnly;
    private bool includesOffTopic;

    /// <summary>Initializes a new instance of the <see cref="GameReviews"/> class.</summary>
    /// <param name="appId">The game.</param>
    /// <param name="store">Reads the reviews.</param>
    /// <param name="images">Downloads the pictures in them.</param>
    /// <param name="videos">Plays the clips in them.</param>
    public GameReviews(uint appId, ISteamStore store, IImageLoader images, IVideoPlayer videos)
    {
        this.appId = appId;
        this.store = store;
        this.images = images;
        this.videos = videos;
        query = Query();
        Pager = new Pager(page => _ = Turn(page), pageSize);
        ResetCommand = new AsyncRelayCommand(Reset);
        RetryCommand = new AsyncRelayCommand(() => Read(wanted));
    }

    /// <inheritdoc />
    public event Action? Turned;

    /// <inheritdoc />
    public IReadOnlyList<string> Sorts { get; } = ["Most helpful", "Most recent", "Recently updated", "Funniest"];

    /// <inheritdoc />
    public int SortIndex
    {
        get => sortIndex;
        set => Choose(ref sortIndex, value, Sorts);
    }

    /// <inheritdoc />
    public IReadOnlyList<string> Kinds { get; } = ["All reviews", "Positive only", "Negative only"];

    /// <inheritdoc />
    public int KindIndex
    {
        get => kindIndex;
        set => Choose(ref kindIndex, value, Kinds);
    }

    /// <inheritdoc />
    public IReadOnlyList<string> Periods { get; } = ["All time", "Past 30 days", "Past 90 days", "Past 6 months", "Past year"];

    /// <inheritdoc />
    public int PeriodIndex
    {
        get => periodIndex;
        set => Choose(ref periodIndex, value, Periods);
    }

    /// <inheritdoc />
    public IReadOnlyList<string> Playtimes { get; } = ["Any playtime", "Under 2 hours", "2 to 10 hours", "10 to 100 hours", "Over 100 hours"];

    /// <inheritdoc />
    public int PlaytimeIndex
    {
        get => playtimeIndex;
        set => Choose(ref playtimeIndex, value, Playtimes);
    }

    /// <inheritdoc />
    public IReadOnlyList<string> Purchases { get; } = ["Steam purchases", "All purchases", "Other purchases"];

    /// <inheritdoc />
    public int PurchaseIndex
    {
        get => purchaseIndex;
        set => Choose(ref purchaseIndex, value, Purchases);
    }

    /// <inheritdoc />
    public IReadOnlyList<string> Languages { get; } = ["English", "All languages"];

    /// <inheritdoc />
    public int LanguageIndex
    {
        get => languageIndex;
        set => Choose(ref languageIndex, value, Languages);
    }

    /// <inheritdoc />
    public bool IsSteamDeckOnly
    {
        get => isSteamDeckOnly;
        set
        {
            if (SetProperty(ref isSteamDeckOnly, value))
            {
                _ = Restart();
            }
        }
    }

    /// <inheritdoc />
    public bool IncludesOffTopic
    {
        get => includesOffTopic;
        set
        {
            if (SetProperty(ref includesOffTopic, value))
            {
                _ = Restart();
            }
        }
    }

    /// <inheritdoc />
    public bool IsFiltered => kindIndex != 0 || periodIndex != 0 || playtimeIndex != 0 || purchaseIndex != 0 || languageIndex != 0 || isSteamDeckOnly || includesOffTopic;

    /// <inheritdoc />
    [ObservableProperty]
    public partial IReadOnlyList<IReviewItem> Items { get; private set; } = [];

    /// <inheritdoc />
    [ObservableProperty]
    public partial string Summary { get; private set; } = string.Empty;

    /// <inheritdoc />
    [ObservableProperty]
    public partial bool IsLoading { get; private set; }

    /// <inheritdoc />
    [ObservableProperty]
    public partial bool IsEmpty { get; private set; }

    /// <inheritdoc />
    [ObservableProperty]
    public partial string? ErrorMessage { get; private set; }

    /// <inheritdoc />
    public IPager Pager { get; }

    /// <inheritdoc />
    public IRelayCommand ResetCommand { get; }

    /// <inheritdoc />
    public IRelayCommand RetryCommand { get; }

    /// <inheritdoc />
    public Task Load(CancellationToken cancellation = default)
    {
        abandonment.Dispose();
        abandonment = cancellation.Register(lifetime.Cancel);
        return Restart();
    }

    /// <inheritdoc />
    public void Dispose()
    {
        abandonment.Dispose();
        lifetime.Cancel();
        Show([]);
    }

    private void Choose(ref int field, int value, IReadOnlyList<string> names, [CallerMemberName] string? property = null)
    {
        // A box being taken off the screen reports that nothing is chosen.
        if (value >= 0 && value < names.Count && value != field)
        {
            field = value;
            OnPropertyChanged(property);
            _ = Restart();
        }
    }

    private Task Reset()
    {
        kindIndex = periodIndex = playtimeIndex = purchaseIndex = languageIndex = 0;
        isSteamDeckOnly = includesOffTopic = false;
        OnPropertyChanged(string.Empty);
        return Restart();
    }

    private StoreReviewQuery Query()
        => new()
        {
            AppId = appId,
            Sort = (ReviewSort)sortIndex,
            Kind = (ReviewKind)kindIndex,
            Purchase = (ReviewPurchase)purchaseIndex,
            IsAllLanguages = languageIndex == 1,
            Since = periodDays[periodIndex] is int days ? DateTimeOffset.UtcNow.AddDays(-days) : null,
            MinimumHours = playtimeHours[playtimeIndex].Minimum,
            MaximumHours = playtimeHours[playtimeIndex].Maximum,
            IsSteamDeckOnly = isSteamDeckOnly,
            IncludesOffTopic = includesOffTopic,
            Count = pageSize
        };

    // What was read no longer answers what is chosen, so it goes at once.
    private Task Restart()
    {
        query = Query();
        pages.Clear();
        isEnded = false;
        IsEmpty = false;
        Summary = string.Empty;
        Show([]);
        Pager.Show(0, 0);
        OnPropertyChanged(nameof(IsFiltered));
        return Read(0);
    }

    private async Task Turn(int page)
    {
        if (page >= pages.Count)
        {
            await Read(page);
            return;
        }

        // Going back to a page already read drops whatever was still on its way.
        await request.CancelAsync();
        IsLoading = false;
        Pager.IsBusy = false;
        ErrorMessage = null;
        Present(page);
        Turned?.Invoke();
    }

    private async Task Read(int page)
    {
        request.Cancel();
        if (lifetime.IsCancellationRequested)
        {
            return;
        }

        CancellationTokenSource current = CancellationTokenSource.CreateLinkedTokenSource(lifetime.Token);
        request = current;
        wanted = page;
        ErrorMessage = null;
        IsLoading = true;
        Pager.IsBusy = true;
        try
        {
            string? cursor = page > 0 ? pages[page - 1].Cursor : null;
            StoreReviewPage read = await store.GetReviews(query with { Cursor = cursor }, current.Token);
            if (current.IsCancellationRequested)
            {
                return;
            }

            // Past the last review there is an empty page, which leads to itself.
            isEnded = read.Reviews.Count == 0 || string.IsNullOrEmpty(read.Cursor) || read.Cursor == cursor;
            if (page == 0)
            {
                pages.Add(read);
                IsEmpty = read.Reviews.Count == 0;
                Summary = Summarize(read);
            }
            else if (read.Reviews.Count > 0)
            {
                pages.Add(read);
            }

            Present(Math.Min(page, pages.Count - 1));
            if (page > 0)
            {
                Turned?.Invoke();
            }

            IsLoading = false;
            Pager.IsBusy = false;
        }
        catch (OperationCanceledException) when (current.IsCancellationRequested)
        {
        }
        catch (SteamStoreException exception) when (!current.IsCancellationRequested)
        {
            ErrorMessage = exception.Message;
            IsLoading = false;
            Pager.IsBusy = false;
        }
    }

    private void Present(int page)
    {
        Show(pages[page].Reviews.Select(x => (IReviewItem)new ReviewItem(appId, x, images, videos)).ToList());

        // The store's count only says how many pages to expect; there is always one further while it has more to give.
        int read = pages.Sum(x => x.Reviews.Count);
        bool hasMore = !isEnded && pages[0].Total > read;
        int known = pages.Count * pageSize;
        Pager.Show(page, hasMore ? Math.Max(pages[0].Total, known + 1) : known);
    }

    private void Show(IReadOnlyList<IReviewItem> items)
    {
        IReadOnlyList<IReviewItem> previous = Items;
        Items = items;
        foreach (IReviewItem item in previous)
        {
            item.Dispose();
        }

        // Each stops its own downloads once disposed, and one that cannot be had is only left out.
        foreach (IReviewItem item in items)
        {
            _ = item.Load(lifetime.Token);
        }
    }

    // The store only counts the verdicts when every kind of review is asked for.
    private string Summarize(StoreReviewPage first)
    {
        long counted = (long)first.Positive + first.Negative;
        if (first.Reviews.Count == 0)
        {
            return string.Empty;
        }

        return counted > 0 && first.ScoreLabel is string label
            ? string.Create(CultureInfo.InvariantCulture, $"{label}: {first.Positive * 100L / counted}% of {counted:N0} matching reviews are positive")
            : string.Create(CultureInfo.InvariantCulture, $"{first.Total:N0} matching {(first.Total == 1 ? "review" : "reviews")}");
    }
}
