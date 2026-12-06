namespace Markwardt.SteamCurator;

/// <summary>The reviews of one verdict on a game's information screen, the most helpful first, a page at a time.</summary>
internal interface IReviewColumn : INotifyPropertyChanged, IDisposable
{
    /// <summary>Raised when another page than the first has been turned to or back from.</summary>
    event Action? Turned;

    /// <summary>Gets whether the reviews recommend the game.</summary>
    bool IsPositive { get; }

    /// <summary>Gets the name of the column.</summary>
    string Heading { get; }

    /// <summary>Gets how many reviews there are, or nothing before that is known.</summary>
    string CountText { get; }

    /// <summary>Gets the reviews of the shown page.</summary>
    IReadOnlyList<IReviewItem> Items { get; }

    /// <summary>Gets whether a page is being read.</summary>
    bool IsLoading { get; }

    /// <summary>Gets whether there is no review of this verdict.</summary>
    bool IsEmpty { get; }

    /// <summary>Gets the words for there being no review of this verdict.</summary>
    string EmptyText { get; }

    /// <summary>Gets why a page could not be read.</summary>
    string? ErrorMessage { get; }

    /// <summary>Gets the turning of the pages.</summary>
    IPager Pager { get; }

    /// <summary>Gets the command that reads again what could not be read.</summary>
    IRelayCommand RetryCommand { get; }

    /// <summary>Reads the first page.</summary>
    /// <param name="cancellation">Abandons this and all later reading.</param>
    /// <returns>A task that completes when the page is shown.</returns>
    Task Load(CancellationToken cancellation = default);
}

/// <inheritdoc cref="IReviewColumn" />
internal sealed partial class ReviewColumn : ObservableObject, IReviewColumn
{
    private readonly uint appId;
    private readonly ReviewKind kind;
    private readonly ISteamStore store;
    private readonly IImageLoader images;
    private readonly IVideoPlayer videos;
    private readonly int pageSize = 10;
    private readonly CancellationTokenSource lifetime = new();

    // The pages read so far. Steam only gives the way to a page with the one before it.
    private readonly List<StoreReviewPage> pages = [];
    private CancellationTokenSource request = new();
    private CancellationTokenRegistration abandonment;
    private bool isEnded;
    private int wanted;

    /// <summary>Initializes a new instance of the <see cref="ReviewColumn"/> class.</summary>
    /// <param name="appId">The game.</param>
    /// <param name="kind">Which verdict the column shows.</param>
    /// <param name="store">Reads the reviews.</param>
    /// <param name="images">Downloads the pictures in them.</param>
    /// <param name="videos">Plays the clips in them.</param>
    public ReviewColumn(uint appId, ReviewKind kind, ISteamStore store, IImageLoader images, IVideoPlayer videos)
    {
        this.appId = appId;
        this.kind = kind;
        this.store = store;
        this.images = images;
        this.videos = videos;
        Pager = new Pager(page => _ = Turn(page), pageSize);
        RetryCommand = new AsyncRelayCommand(() => Read(wanted));
    }

    /// <inheritdoc />
    public event Action? Turned;

    /// <inheritdoc />
    public bool IsPositive => kind == ReviewKind.Positive;

    /// <inheritdoc />
    public string Heading => IsPositive ? "POSITIVE REVIEWS" : "NEGATIVE REVIEWS";

    /// <inheritdoc />
    public string EmptyText => IsPositive ? "No positive reviews." : "No negative reviews.";

    /// <inheritdoc />
    [ObservableProperty]
    public partial string CountText { get; private set; } = string.Empty;

    /// <inheritdoc />
    [ObservableProperty]
    public partial IReadOnlyList<IReviewItem> Items { get; private set; } = [];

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
    public IRelayCommand RetryCommand { get; }

    /// <inheritdoc />
    public Task Load(CancellationToken cancellation = default)
    {
        abandonment.Dispose();
        abandonment = cancellation.Register(lifetime.Cancel);
        pages.Clear();
        isEnded = false;
        IsEmpty = false;
        CountText = string.Empty;
        Show([]);
        Pager.Show(0, 0);
        return Read(0);
    }

    /// <inheritdoc />
    public void Dispose()
    {
        abandonment.Dispose();
        lifetime.Cancel();
        Show([]);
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
            StoreReviewPage read = await store.GetReviews(new() { AppId = appId, Kind = kind, Cursor = cursor, Count = pageSize }, current.Token);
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
                CountText = IsEmpty ? string.Empty : string.Create(CultureInfo.InvariantCulture, $"{read.Total:N0}");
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
}
