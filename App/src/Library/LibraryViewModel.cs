namespace Markwardt.SteamCurator;

/// <summary>The state behind the lists of games of a signed in account.</summary>
internal interface ILibraryViewModel : INotifyPropertyChanged
{
    /// <summary>Raised, with a message for the user, when Steam no longer accepts the saved session.</summary>
    event Action<string>? SessionRejected;

    /// <summary>Gets the list being shown.</summary>
    GameList List { get; }

    /// <summary>Gets whether the owned games are shown.</summary>
    bool IsOwnedList { get; }

    /// <summary>Gets whether the wishlist is shown.</summary>
    bool IsWishlistList { get; }

    /// <summary>Gets whether all games are shown.</summary>
    bool IsAllList { get; }

    /// <summary>Gets whether the ignored games are shown.</summary>
    bool IsIgnoredList { get; }

    /// <summary>Gets whether the recommendations are shown.</summary>
    bool IsRecommendedList { get; }

    /// <summary>Gets the recommendation screen, which uses the same filters as the lists.</summary>
    IRecommendations Recommendations { get; }

    /// <summary>Gets the heading of the shown list.</summary>
    string Title { get; }

    /// <summary>Gets or sets the text that game names must contain.</summary>
    string NameFilter { get; set; }

    /// <summary>Gets the tag filter, which applies to whichever list is shown.</summary>
    ITagFilter Tags { get; }

    /// <summary>Gets the games of the shown list that pass the filters, in the list's order.</summary>
    ObservableCollection<IGameEntry> Games { get; }

    /// <summary>Gets a count of the shown games.</summary>
    string Summary { get; }

    /// <summary>Gets what is being loaded, or null when nothing is.</summary>
    string? Status { get; }

    /// <summary>Gets what last went wrong.</summary>
    string? ErrorMessage { get; }

    /// <summary>Gets whether the list of all games has further pages.</summary>
    bool CanLoadMore { get; }

    /// <summary>Gets the open information screen, or null when a list is shown.</summary>
    IGameDetails? Details { get; }

    /// <summary>Gets the latest reading of the list of all games, completed when none is under way.</summary>
    Task Searching { get; }

    /// <summary>Gets the command that shows a list.</summary>
    IRelayCommand<GameList> ShowCommand { get; }

    /// <summary>Gets the command that rereads the owned, wishlisted and ignored games.</summary>
    IAsyncRelayCommand RefreshCommand { get; }

    /// <summary>Gets the command that reads the next page of all games.</summary>
    IRelayCommand LoadMoreCommand { get; }

    /// <summary>Gets the command that returns from an information screen to the list.</summary>
    IRelayCommand CloseDetailsCommand { get; }

    /// <summary>Starts showing an account that has just signed in.</summary>
    /// <param name="session">The session, used to refresh.</param>
    /// <param name="signIn">What signing in returned.</param>
    /// <returns>A task that completes when the lists are loaded.</returns>
    Task Open(SteamSession session, SteamSignIn signIn);

    /// <summary>Abandons all work and forgets the account.</summary>
    void Close();
}

/// <inheritdoc cref="ILibraryViewModel" />
internal sealed partial class LibraryViewModel : ObservableObject, ILibraryViewModel, IGameActions, IRecommendationHost
{
    private readonly ISteamLibrary library;
    private readonly ISteamStore store;
    private readonly ISteamAccount account;
    private readonly IImageLoader images;
    private readonly IAppraisalStore appraisalStore;
    private readonly TimeSpan searchDelay;
    private readonly int pageSize = 50;
    private readonly int infoBatchSize = 100;
    private readonly Dictionary<uint, IGameEntry> entries = [];
    private readonly Dictionary<uint, Appraisal> appraisals = [];
    private bool areAppraisalsLoaded;
    private SteamSession? session;
    private SteamSignIn? pending;
    private WebSignIn? web;
    private string country = "US";
    private bool areListsLoaded;
    private bool isEditable;
    private CancellationTokenSource lifetime = new();
    private CancellationTokenSource search = new();
    private CancellationTokenSource details = new();
    private ObservableCollection<IGameEntry>? allGames;
    private int nextStart;
    private int allTotal;

    /// <summary>Initializes a new instance of the <see cref="LibraryViewModel"/> class.</summary>
    /// <param name="library">Reads the owned games.</param>
    /// <param name="store">Reads the store's catalog.</param>
    /// <param name="account">Reads and changes the wishlist and ignored games.</param>
    /// <param name="images">Downloads pictures.</param>
    /// <param name="appraisalStore">Keeps the user's appraisals.</param>
    /// <param name="recommender">Finds recommendations.</param>
    /// <param name="searchDelay">How long a changed filter must rest before all games are searched again.</param>
    public LibraryViewModel(ISteamLibrary library, ISteamStore store, ISteamAccount account, IImageLoader images, IAppraisalStore appraisalStore, IRecommender recommender, TimeSpan searchDelay)
    {
        this.library = library;
        this.store = store;
        this.account = account;
        this.images = images;
        this.appraisalStore = appraisalStore;
        this.searchDelay = searchDelay;
        Tags = new TagFilter();
        Tags.Changed += Apply;
        ShowCommand = new RelayCommand<GameList>(Show);
        RefreshCommand = new AsyncRelayCommand(Refresh);
        LoadMoreCommand = new RelayCommand(LoadMore);
        CloseDetailsCommand = new RelayCommand(CloseDetails);
        Recommendations = new Recommendations(this, recommender, store, images);
        RefreshCommand.PropertyChanged += (_, _) => Recommendations.Reconsider();
    }

    /// <inheritdoc />
    public event Action<string>? SessionRejected;

    /// <inheritdoc />
    [ObservableProperty]
    public partial GameList List { get; private set; }

    /// <inheritdoc />
    public bool IsOwnedList => List == GameList.Owned;

    /// <inheritdoc />
    public bool IsWishlistList => List == GameList.Wishlist;

    /// <inheritdoc />
    public bool IsAllList => List == GameList.All;

    /// <inheritdoc />
    public bool IsIgnoredList => List == GameList.Ignored;

    /// <inheritdoc />
    public bool IsRecommendedList => List == GameList.Recommended;

    /// <inheritdoc />
    public IRecommendations Recommendations { get; }

    /// <inheritdoc />
    bool IRecommendationHost.CanRecommend => areAppraisalsLoaded && !RefreshCommand.IsRunning;

    /// <inheritdoc />
    string IRecommendationHost.Country => country;

    /// <inheritdoc />
    public string Title => List switch
    {
        GameList.Owned => "Your games, most recently played first",
        GameList.Wishlist => "Your wishlist, highest rated first",
        GameList.All => "All games, highest rated first",
        GameList.Recommended => "Recommended for you",
        _ => "Ignored games"
    };

    /// <inheritdoc />
    [ObservableProperty]
    public partial string NameFilter { get; set; } = string.Empty;

    /// <inheritdoc />
    public ITagFilter Tags { get; }

    /// <inheritdoc />
    [ObservableProperty]
    public partial ObservableCollection<IGameEntry> Games { get; private set; } = [];

    /// <inheritdoc />
    [ObservableProperty]
    public partial string Summary { get; private set; } = string.Empty;

    /// <inheritdoc />
    [ObservableProperty]
    public partial string? Status { get; private set; }

    /// <inheritdoc />
    [ObservableProperty]
    public partial string? ErrorMessage { get; private set; }

    /// <inheritdoc />
    [ObservableProperty]
    public partial bool CanLoadMore { get; private set; }

    /// <inheritdoc />
    [ObservableProperty]
    public partial IGameDetails? Details { get; private set; }

    /// <inheritdoc />
    public Task Searching { get; private set; } = Task.CompletedTask;

    /// <inheritdoc />
    public IRelayCommand<GameList> ShowCommand { get; }

    /// <inheritdoc />
    public IAsyncRelayCommand RefreshCommand { get; }

    /// <inheritdoc />
    public IRelayCommand LoadMoreCommand { get; }

    /// <inheritdoc />
    public IRelayCommand CloseDetailsCommand { get; }

    /// <inheritdoc />
    public Task Open(SteamSession session, SteamSignIn signIn)
    {
        Close();
        this.session = session;
        pending = signIn;
        return RefreshCommand.ExecuteAsync(null);
    }

    /// <inheritdoc />
    public void Close()
    {
        session = null;
        pending = null;
        web = null;
        areListsLoaded = false;
        isEditable = false;
        lifetime.Cancel();
        lifetime = new();
        RefreshCommand.Cancel();
        search.Cancel();
        CloseDetails();
        entries.Clear();
        appraisals.Clear();
        areAppraisalsLoaded = false;
        allGames = null;
        Games = [];
        List = GameList.Owned;
        NameFilter = string.Empty;
        Tags.Reset();
        CanLoadMore = false;
        Status = null;
        ErrorMessage = null;
        Summary = string.Empty;
        Recommendations.Reset();
    }

    /// <inheritdoc />
    public string? TagName(int tagId)
        => Tags.Name(tagId);

    /// <inheritdoc />
    public Task ToggleWishlist(IGameEntry entry)
    {
        bool target = !entry.IsWishlisted;
        return Change(entry, (signIn, cancellation) => account.SetWishlisted(signIn, entry.AppId, target, cancellation), () => entry.IsWishlisted = target);
    }

    /// <inheritdoc />
    public Task ToggleIgnore(IGameEntry entry)
    {
        bool target = !entry.IsIgnored;
        return Change(entry, (signIn, cancellation) => account.SetIgnored(signIn, entry.AppId, target, cancellation), () => entry.IsIgnored = target);
    }

    /// <inheritdoc />
    public async Task Appraise(IGameEntry entry, Appraisal? appraisal)
    {
        if (session is not SteamSession current || !areAppraisalsLoaded)
        {
            return;
        }

        ErrorMessage = null;
        try
        {
            // Not canceled by signing out: what the user has chosen should be kept.
            await appraisalStore.Set(current.AccountName, entry.AppId, appraisal);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or InvalidDataException)
        {
            ErrorMessage = $"{entry.Name}: the appraisal could not be saved. {exception.Message}";
            return;
        }

        if (session != current)
        {
            return;
        }

        if (appraisal is Appraisal value)
        {
            appraisals[entry.AppId] = value;
        }
        else
        {
            appraisals.Remove(entry.AppId);
        }

        entry.Appraisal = appraisal;
    }

    /// <inheritdoc />
    async Task<IReadOnlyList<IGameEntry>> IRecommendationHost.GetAppraised(CancellationToken cancellation)
    {
        List<IGameEntry> appraised = appraisals.Keys.Select(Entry).ToList();

        // Filtering by tag needs the information, which a refresh may have failed to read.
        uint[] missing = appraised.Where(x => x.Info is null).Select(x => x.AppId).ToArray();
        foreach (StoreGame game in await store.GetGames(missing, country, cancellation))
        {
            Entry(game.AppId).Info = game;
        }

        return appraised;
    }

    /// <inheritdoc />
    bool IRecommendationHost.IsExcluded(uint appId)
        => appraisals.ContainsKey(appId) || (entries.TryGetValue(appId, out IGameEntry? entry) && entry.IsIgnored);

    /// <inheritdoc />
    IGameEntry IRecommendationHost.Entry(uint appId)
        => Entry(appId);

    /// <inheritdoc />
    void IGameActions.Open(IGameEntry entry)
    {
        details.Cancel();
        details = new();
        Details = new GameDetails(entry, store, images, Tags, country);
        _ = Details.Load(details.Token);
    }

    partial void OnListChanged(GameList value)
    {
        OnPropertyChanged(nameof(IsOwnedList));
        OnPropertyChanged(nameof(IsWishlistList));
        OnPropertyChanged(nameof(IsAllList));
        OnPropertyChanged(nameof(IsIgnoredList));
        OnPropertyChanged(nameof(IsRecommendedList));
        OnPropertyChanged(nameof(Title));
    }

    partial void OnNameFilterChanged(string value)
        => Apply();

    private async Task Change(IGameEntry entry, Func<WebSignIn, CancellationToken, Task> request, Action apply)
    {
        if (web is not WebSignIn signIn)
        {
            return;
        }

        CancellationToken cancellation = lifetime.Token;
        ErrorMessage = null;
        try
        {
            // The entry only changes once the store has accepted, so it never shows a change that was not made.
            await request(signIn, cancellation);
            apply();
        }
        catch (OperationCanceledException) when (cancellation.IsCancellationRequested)
        {
        }
        catch (SteamStoreException exception)
        {
            ErrorMessage = $"{entry.Name}: {exception.Message}";
        }
    }

    private async Task Refresh(CancellationToken cancellation = default)
    {
        if (session is not SteamSession current)
        {
            return;
        }

        List<string> problems = [];
        ErrorMessage = null;
        Status = "Refreshing...";

        // A change made while the lists are being reread could be undone on screen by the older answer.
        SetEditable(false);
        try
        {
            await ReadAppraisals(current, problems, cancellation);
            Progress<string> progress = new(stage =>
            {
                if (!cancellation.IsCancellationRequested && Status is not null)
                {
                    Status = stage;
                }
            });
            SteamSignIn signIn = pending ?? await library.Resume(current, progress, cancellation);
            cancellation.ThrowIfCancellationRequested();
            pending = null;
            web = signIn.Web;
            country = signIn.Country;
            if (signIn.Problem is not null)
            {
                problems.Add(signIn.Problem);
            }

            ApplyOwned(signIn.Games);
            ShowLocalList();

            try
            {
                Tags.SetTags(await store.GetTags(cancellation));
            }
            catch (SteamStoreException exception)
            {
                problems.Add(exception.Message);
            }

            await ReadLists(problems, cancellation);
            SetEditable(areListsLoaded);
            ShowLocalList();
            await ReadInfo(problems, cancellation);

            allGames = null;
            if (List == GameList.All)
            {
                StartSearch(false, TimeSpan.Zero);
            }
            else
            {
                ShowLocalList();
            }
        }
        catch (OperationCanceledException) when (cancellation.IsCancellationRequested)
        {
            return;
        }
        catch (SteamLibraryException exception) when (exception.IsSessionRejected)
        {
            SessionRejected?.Invoke(exception.Message);
            return;
        }
        catch (SteamLibraryException exception)
        {
            problems.Add(exception.Message);
        }
        catch (Exception exception)
        {
            // The last line of defense: anything else would otherwise end the process.
            problems.Add($"Unexpected error: {exception.Message}");
        }

        SetEditable(areListsLoaded);
        Status = null;
        if (problems.Count > 0)
        {
            ErrorMessage = string.Join(" ", problems.Distinct());
        }
    }

    // Read once per account: only this app changes them.
    private async Task ReadAppraisals(SteamSession current, List<string> problems, CancellationToken cancellation = default)
    {
        if (areAppraisalsLoaded)
        {
            return;
        }

        try
        {
            IReadOnlyDictionary<uint, Appraisal> saved = await appraisalStore.Load(current.AccountName, cancellation);
            cancellation.ThrowIfCancellationRequested();
            areAppraisalsLoaded = true;
            foreach ((uint appId, Appraisal appraisal) in saved)
            {
                appraisals[appId] = appraisal;
                Entry(appId).Appraisal = appraisal;
            }

            foreach (IGameEntry entry in entries.Values)
            {
                entry.CanAppraise = true;
            }
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or InvalidDataException)
        {
            problems.Add($"Your appraisals could not be read. {exception.Message}");
        }
    }

    private async Task ReadLists(List<string> problems, CancellationToken cancellation = default)
    {
        if (web is null)
        {
            areListsLoaded = false;
            problems.Add("The wishlist and ignored games are unavailable: Steam did not issue a web sign in.");
            return;
        }

        try
        {
            AccountLists lists = await account.GetLists(web, cancellation);
            cancellation.ThrowIfCancellationRequested();
            foreach (IGameEntry entry in entries.Values)
            {
                entry.IsWishlisted = false;
                entry.IsIgnored = false;
            }

            foreach (uint appId in lists.Wishlist)
            {
                Entry(appId).IsWishlisted = true;
            }

            foreach (uint appId in lists.Ignored)
            {
                Entry(appId).IsIgnored = true;
            }

            areListsLoaded = true;
        }
        catch (SteamStoreException exception)
        {
            areListsLoaded = false;
            problems.Add(exception.Message);
        }
    }

    private async Task ReadInfo(List<string> problems, CancellationToken cancellation = default)
    {
        uint[] appIds = entries.Values.Where(x => x.IsOwned || x.IsWishlisted || x.IsIgnored || x.Appraisal is not null).Select(x => x.AppId).ToArray();
        int done = 0;
        try
        {
            foreach (uint[] batch in appIds.Chunk(infoBatchSize))
            {
                Status = $"Loading game information, {done} of {appIds.Length}...";
                IReadOnlyList<StoreGame> games = await store.GetGames(batch, country, cancellation);
                cancellation.ThrowIfCancellationRequested();
                foreach (StoreGame game in games)
                {
                    Entry(game.AppId).Info = game;
                }

                done += batch.Length;
            }
        }
        catch (SteamStoreException exception)
        {
            problems.Add(exception.Message);
        }

        foreach (IGameEntry entry in entries.Values)
        {
            entry.RefreshTags();
        }
    }

    private IGameEntry Entry(uint appId)
    {
        if (!entries.TryGetValue(appId, out IGameEntry? entry))
        {
            entry = new GameEntry(appId, this)
            {
                CanEdit = isEditable,
                CanAppraise = areAppraisalsLoaded,
                Appraisal = appraisals.TryGetValue(appId, out Appraisal appraisal) ? appraisal : null
            };
            entries.Add(appId, entry);
        }

        return entry;
    }

    private void ApplyOwned(IReadOnlyList<OwnedGame> games)
    {
        foreach (IGameEntry entry in entries.Values)
        {
            entry.Owned = null;
        }

        foreach (OwnedGame game in games)
        {
            Entry(game.AppId).Owned = game;
        }
    }

    private void SetEditable(bool value)
    {
        isEditable = value;
        foreach (IGameEntry entry in entries.Values)
        {
            entry.CanEdit = value;
        }
    }

    private void Show(GameList list)
    {
        CloseDetails();
        if (List == list)
        {
            return;
        }

        // Cleared here and not by the canceled search, which may resume before the list has changed.
        if (!Searching.IsCompleted)
        {
            search.Cancel();
            Status = null;
        }

        CanLoadMore = false;
        ErrorMessage = null;
        List = list;
        if (list == GameList.Recommended)
        {
            Summary = string.Empty;
        }
        else if (list != GameList.All)
        {
            ShowLocalList();
        }
        else if (allGames is not null)
        {
            // Returning to results that still fit the filters, less what has been ignored since.
            foreach (IGameEntry ignored in allGames.Where(x => x.IsIgnored).ToList())
            {
                allGames.Remove(ignored);
            }

            Games = allGames;
            CanLoadMore = nextStart < allTotal;
            SummarizeAll();
        }
        else
        {
            StartSearch(false, TimeSpan.Zero);
        }
    }

    private void Apply()
    {
        if (session is null)
        {
            return;
        }

        // Results found with other filters are stale.
        allGames = null;
        Recommendations.MarkStale();
        if (List == GameList.All)
        {
            StartSearch(false, searchDelay);
        }
        else
        {
            ShowLocalList();
        }
    }

    private void ShowLocalList()
    {
        if (List is GameList.All or GameList.Recommended)
        {
            return;
        }

        List<IGameEntry> members = entries.Values
            .Where(x => List switch
            {
                GameList.Owned => x.IsOwned,
                GameList.Wishlist => x.IsWishlisted,
                _ => x.IsIgnored
            })
            .ToList();
        string name = NameFilter.Trim();
        IEnumerable<IGameEntry> matches = members.Where(x => x.Name.Contains(name, StringComparison.CurrentCultureIgnoreCase) && Tags.Matches(x.Info?.TagIds ?? []));
        IOrderedEnumerable<IGameEntry> ordered = List switch
        {
            GameList.Owned => matches.OrderByDescending(x => x.Owned?.LastPlayed ?? DateTimeOffset.MinValue),
            GameList.Wishlist => matches.OrderByDescending(x => x.Info?.RatingScore ?? -1),
            _ => matches.OrderBy(x => x.Name, StringComparer.CurrentCultureIgnoreCase)
        };
        Games = new(ordered.ThenBy(x => x.Name, StringComparer.CurrentCultureIgnoreCase));
        string noun = members.Count == 1 ? "game" : "games";
        Summary = Games.Count == members.Count ? $"{members.Count} {noun}" : $"{Games.Count} of {members.Count} {noun}";
    }

    private void LoadMore()
    {
        if (CanLoadMore)
        {
            StartSearch(true, TimeSpan.Zero);
        }
    }

    private void StartSearch(bool isNextPage, TimeSpan delay)
    {
        search.Cancel();
        search = new();
        ErrorMessage = null;
        CanLoadMore = false;
        if (!isNextPage)
        {
            allGames = null;
            nextStart = 0;
            allTotal = 0;
            Games = [];
            Summary = string.Empty;
        }

        Searching = Search(delay, search.Token);
    }

    private async Task Search(TimeSpan delay, CancellationToken cancellation = default)
    {
        Status = "Searching the store...";
        ObservableCollection<IGameEntry> results = Games;
        try
        {
            await Task.Delay(delay, cancellation);
            StoreSearchPage page = await store.Search(NameFilter.Trim(), Tags.Included, Tags.Excluded, nextStart, pageSize, country, cancellation);
            Dictionary<uint, StoreGame> info = (await store.GetGames(page.AppIds, country, cancellation)).ToDictionary(x => x.AppId);
            cancellation.ThrowIfCancellationRequested();
            foreach (uint appId in page.AppIds)
            {
                IGameEntry entry = Entry(appId);
                entry.Info = info.GetValueOrDefault(appId) ?? entry.Info;

                // The store can repeat a game on a later page when ratings move between requests.
                if (!entry.IsIgnored && !results.Contains(entry))
                {
                    results.Add(entry);
                }
            }

            nextStart += pageSize;
            allTotal = page.Total;
            allGames = results;
            CanLoadMore = nextStart < allTotal;
            SummarizeAll();
        }
        catch (OperationCanceledException) when (cancellation.IsCancellationRequested)
        {
            // Whatever canceled this decides what the status says next.
            return;
        }
        catch (SteamStoreException exception)
        {
            ErrorMessage = exception.Message;

            // Leaves the button there to try again.
            CanLoadMore = true;
        }

        Status = null;
    }

    private void SummarizeAll()
        => Summary = string.Create(CultureInfo.InvariantCulture, $"{Games.Count:N0} shown of {allTotal:N0} games");

    private void CloseDetails()
    {
        details.Cancel();
        Details = null;
    }
}
