namespace Markwardt.SteamCurator;

/// <summary>The state behind the lists of games of a signed in account.</summary>
internal interface ILibraryViewModel : INotifyPropertyChanged, IFilterChoices
{
    /// <summary>Raised, with a message for the user, when Steam no longer accepts the saved session.</summary>
    event Action<string>? SessionRejected;

    /// <summary>Gets the list being shown.</summary>
    GameList List { get; }

    /// <summary>Gets whether the ignored games or the recommendations are shown, which are left to return to the games.</summary>
    bool IsSecondaryList { get; }

    /// <summary>Gets whether the recommendations are shown.</summary>
    bool IsRecommendedList { get; }

    /// <summary>Gets the recommendation screen, which uses the same filters as the lists.</summary>
    IRecommendations Recommendations { get; }

    /// <summary>Gets the heading of the shown list.</summary>
    string Title { get; }

    /// <summary>Gets or sets the text that game names must contain.</summary>
    string NameFilter { get; set; }

    /// <summary>Gets how many tags, traits and kinds of ownership are chosen, counting each other filter in use as one more.</summary>
    int ChosenFilterCount { get; }

    /// <summary>Gets whether anything but the name is filtered by.</summary>
    bool HasChosenFilters { get; }

    /// <summary>Gets whether the filter sidebar is open rather than collapsed.</summary>
    bool AreFiltersOpen { get; }

    /// <summary>
    /// Gets the games of the shown list that pass the filters, in the list's order. For games of the store, those read so far.
    /// </summary>
    IReadOnlyList<IGameEntry> Games { get; }

    /// <summary>Gets the cards of the shown page of <see cref="Games"/>.</summary>
    ICardPage Page { get; }

    /// <summary>Gets which page of the list is shown.</summary>
    IPager Pager { get; }

    /// <summary>Gets a count of the shown games.</summary>
    string Summary { get; }

    /// <summary>Gets what is being loaded, or null when nothing is.</summary>
    string? Status { get; }

    /// <summary>Gets what last went wrong.</summary>
    string? ErrorMessage { get; }

    /// <summary>Gets whether reading the store stopped short and can be continued.</summary>
    bool CanRetry { get; }

    /// <summary>Gets the label of the button that continues it.</summary>
    string RetryText { get; }

    /// <summary>Gets the open information screen, or null when a list is shown.</summary>
    IGameDetails? Details { get; }

    /// <summary>Gets the screen where the default filters are chosen, or null when it is not open.</summary>
    IDefaultsEditor? DefaultsEditor { get; }

    /// <summary>Gets whether a list is shown, rather than an information screen or the default filters.</summary>
    bool IsBrowsing { get; }

    /// <summary>Gets the latest search of the store, completed when none is under way.</summary>
    Task Searching { get; }

    /// <summary>Gets the command that opens or collapses the filter sidebar.</summary>
    IRelayCommand ToggleFiltersCommand { get; }

    /// <summary>Gets the command that stops filtering by anything but the name.</summary>
    IRelayCommand ClearFiltersCommand { get; }

    /// <summary>Gets the command that goes back to the default filters.</summary>
    IRelayCommand ResetFiltersCommand { get; }

    /// <summary>Gets the command that opens the screen where the default filters are chosen.</summary>
    IRelayCommand EditDefaultsCommand { get; }

    /// <summary>Gets the command that shows a list.</summary>
    IRelayCommand<GameList> ShowCommand { get; }

    /// <summary>Gets the command that shows the recommendations, or returns to the games from them.</summary>
    IRelayCommand ToggleRecommendationsCommand { get; }

    /// <summary>Gets the command that rereads the owned, wishlisted and ignored games, changing the lists as answers arrive.</summary>
    IAsyncRelayCommand RefreshCommand { get; }

    /// <summary>Gets the command that tries again what <see cref="CanRetry"/> refers to.</summary>
    IRelayCommand RetryCommand { get; }

    /// <summary>Gets the command that returns from an information screen to the list.</summary>
    IRelayCommand CloseDetailsCommand { get; }

    /// <summary>Starts showing an account: what was last read of it at once, then what Steam answers as it arrives.</summary>
    /// <param name="session">The session, used to read from Steam.</param>
    /// <returns>A task that completes when the lists are loaded.</returns>
    Task Open(SteamSession session);

    /// <summary>Abandons all work and forgets the account.</summary>
    void Close();

    /// <summary>Closes and also removes what was saved of the account's lists.</summary>
    /// <returns>A task that completes when nothing is saved.</returns>
    Task Forget();
}

/// <inheritdoc cref="ILibraryViewModel" />
internal sealed partial class LibraryViewModel : ObservableObject, ILibraryViewModel, IGameActions, IRecommendationHost
{
    private readonly ISteamLibrary library;
    private readonly ISteamStore store;
    private readonly ISteamAccount account;
    private readonly IImageLoader images;
    private readonly IAppraisalStore appraisalStore;
    private readonly ILibraryCache cache;
    private readonly IVideoPlayer videos;
    private readonly IDefaultsStore defaultsStore;
    private readonly TimeSpan searchDelay;
    private readonly int searchSize = 50;

    // The largest page the store gives, for filters that only this machine applies and so leave few of each page.
    private readonly int searchSizeSifted = 100;
    private readonly int infoBatchSize = 100;

    // The most store requests one reading makes, since filtering here can leave very few games of each.
    private readonly int searchLimit = 10;
    private readonly Dictionary<uint, IGameEntry> entries = [];
    private readonly Dictionary<uint, Appraisal> appraisals = [];
    private readonly HashSet<uint> kept = [];
    private readonly HashSet<uint> described = [];
    private readonly Dictionary<uint, bool> wishlistChanges = [];
    private readonly Dictionary<uint, bool> ignoreChanges = [];
    private bool areAppraisalsLoaded;
    private bool isCountryKnown;
    private FilterDefaults defaults = new();
    private bool areDefaultsLoaded;
    private bool isCacheRead;
    private bool isRefreshing;
    private SteamSession? session;
    private WebSignIn? web;
    private string country = "US";
    private bool areListsLoaded;
    private IReadOnlyList<StoreTag> storeTags = [];
    private CancellationTokenSource lifetime = new();
    private CancellationTokenSource search = new();
    private CancellationTokenSource details = new();
    private List<IGameEntry>? results;
    private int nextStart;
    private int allTotal;
    private int wantedPage;

    /// <summary>Initializes a new instance of the <see cref="LibraryViewModel"/> class.</summary>
    /// <param name="library">Reads the owned games.</param>
    /// <param name="store">Reads the store's catalog.</param>
    /// <param name="account">Reads and changes the wishlist and ignored games.</param>
    /// <param name="images">Downloads pictures.</param>
    /// <param name="appraisalStore">Keeps the user's appraisals.</param>
    /// <param name="recommender">Finds recommendations.</param>
    /// <param name="cache">Keeps the lists between runs.</param>
    /// <param name="videos">Plays the videos of an information screen.</param>
    /// <param name="defaultsStore">Keeps the user's default filters.</param>
    /// <param name="searchDelay">How long a changed filter must rest before all games are searched again.</param>
    public LibraryViewModel(ISteamLibrary library, ISteamStore store, ISteamAccount account, IImageLoader images, IAppraisalStore appraisalStore, IRecommender recommender, ILibraryCache cache, IVideoPlayer videos, IDefaultsStore defaultsStore, TimeSpan searchDelay)
    {
        this.library = library;
        this.store = store;
        this.account = account;
        this.images = images;
        this.appraisalStore = appraisalStore;
        this.cache = cache;
        this.videos = videos;
        this.defaultsStore = defaultsStore;
        this.searchDelay = searchDelay;
        Ownership = new OwnershipFilter();
        Ownership.Changed += Apply;
        Tags = new TagFilter();
        Tags.Changed += Apply;
        Traits = new TraitFilter();
        Traits.Changed += Apply;
        Appraisals = new AppraisalFilter();
        Appraisals.Changed += Apply;
        Rating = new RatingFilter();
        Rating.Changed += Apply;
        Release = new ReleaseFilter();
        Release.Changed += Apply;
        Price = new PriceFilter();
        Price.Changed += Apply;
        ToggleFiltersCommand = new RelayCommand(() => AreFiltersOpen = !AreFiltersOpen);
        ClearFiltersCommand = new RelayCommand(ClearFilters);
        ResetFiltersCommand = new RelayCommand(ResetFilters, () => !defaults.IsChosenIn(this));
        EditDefaultsCommand = new RelayCommand(EditDefaults, () => areDefaultsLoaded);
        ShowCommand = new RelayCommand<GameList>(Show);
        ToggleRecommendationsCommand = new RelayCommand(() => Show(IsRecommendedList && IsBrowsing ? GameList.All : GameList.Recommended));
        RefreshCommand = new AsyncRelayCommand(Refresh);
        RetryCommand = new RelayCommand(Retry);
        Page = new CardPage(store, images);
        Pager = new Pager(Turn);
        CloseDetailsCommand = new RelayCommand(CloseDetails);
        Recommendations = new Recommendations(this, recommender, store, images);
    }

    /// <inheritdoc />
    public event Action<string>? SessionRejected;

    /// <inheritdoc />
    [ObservableProperty]
    public partial GameList List { get; private set; }

    /// <inheritdoc />
    public bool IsSecondaryList => List != GameList.All;

    /// <inheritdoc />
    public bool IsRecommendedList => List == GameList.Recommended;

    /// <inheritdoc />
    public IRecommendations Recommendations { get; }

    /// <inheritdoc />
    bool IRecommendationHost.CanRecommend => areAppraisalsLoaded;

    /// <inheritdoc />
    string IRecommendationHost.Country => country;

    /// <inheritdoc />
    public string Title => List switch
    {
        GameList.Recommended => "Recommended for you",
        GameList.Ignored => "Ignored games",
        _ => Ownership.Included switch
        {
            GameOwnership.None => (Appraisals.IsActive ? StoreSearchOrder.Rating : Release.Value.SearchOrder(Today)) switch
            {
                StoreSearchOrder.Newest => "All games, newest first",
                StoreSearchOrder.Upcoming => "All games, soonest first",
                _ => "All games, highest rated first"
            },
            GameOwnership.Wishlisted => "Your wishlist, highest rated first",
            _ when IsByLastPlayed => "Your games, most recently played first",
            _ => "Your games and wishlist, highest rated first"
        }
    };

    /// <inheritdoc />
    [ObservableProperty]
    public partial string NameFilter { get; set; } = string.Empty;

    /// <inheritdoc />
    public IOwnershipFilter Ownership { get; }

    /// <inheritdoc />
    public ITagFilter Tags { get; }

    /// <inheritdoc />
    public ITraitFilter Traits { get; }

    /// <inheritdoc />
    public IAppraisalFilter Appraisals { get; }

    /// <inheritdoc />
    public IRangeFilter Rating { get; }

    /// <inheritdoc />
    public IReleaseFilter Release { get; }

    /// <inheritdoc />
    public IRangeFilter Price { get; }

    /// <inheritdoc />
    public int ChosenFilterCount => Ownership.ChosenCount + Tags.ChosenCount + Traits.ChosenCount
        + new[] { Appraisals.IsActive, Rating.IsActive, Release.IsActive, Price.IsActive }.Count(x => x);

    /// <inheritdoc />
    public bool HasChosenFilters => ChosenFilterCount > 0;

    /// <inheritdoc />
    [ObservableProperty]
    public partial bool AreFiltersOpen { get; private set; } = true;

    /// <inheritdoc />
    [ObservableProperty]
    public partial IReadOnlyList<IGameEntry> Games { get; private set; } = [];

    /// <inheritdoc />
    public ICardPage Page { get; }

    /// <inheritdoc />
    public IPager Pager { get; }

    /// <inheritdoc />
    [ObservableProperty]
    public partial string Summary { get; private set; } = string.Empty;

    /// <inheritdoc />
    public string? Status => SearchStatus ?? RefreshStatus;

    /// <inheritdoc />
    [ObservableProperty]
    public partial string? ErrorMessage { get; private set; }

    /// <inheritdoc />
    [ObservableProperty]
    public partial bool CanRetry { get; private set; }

    /// <inheritdoc />
    [ObservableProperty]
    public partial string RetryText { get; private set; } = string.Empty;

    /// <inheritdoc />
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsBrowsing))]
    public partial IGameDetails? Details { get; private set; }

    /// <inheritdoc />
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsBrowsing))]
    public partial IDefaultsEditor? DefaultsEditor { get; private set; }

    /// <inheritdoc />
    public bool IsBrowsing => Details is null && DefaultsEditor is null;

    /// <inheritdoc />
    public Task Searching { get; private set; } = Task.CompletedTask;

    /// <inheritdoc />
    public IRelayCommand ToggleFiltersCommand { get; }

    /// <inheritdoc />
    public IRelayCommand ClearFiltersCommand { get; }

    /// <inheritdoc />
    public IRelayCommand ResetFiltersCommand { get; }

    /// <inheritdoc />
    public IRelayCommand EditDefaultsCommand { get; }

    /// <inheritdoc />
    public IRelayCommand<GameList> ShowCommand { get; }

    /// <inheritdoc />
    public IRelayCommand ToggleRecommendationsCommand { get; }

    /// <inheritdoc />
    public IAsyncRelayCommand RefreshCommand { get; }

    /// <inheritdoc />
    public IRelayCommand RetryCommand { get; }

    /// <inheritdoc />
    public IRelayCommand CloseDetailsCommand { get; }

    // Kept apart so that a search ending does not hide that a refresh is still under way, and the other way round.
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Status))]
    private partial string? SearchStatus { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Status))]
    private partial string? RefreshStatus { get; set; }

    private bool IsEditable => web is not null && areListsLoaded;

    // What belongs to the account and appraisals are only known here, so games asked for by them are listed from what this
    // machine has. Everything else is searched for in the store.
    private bool IsSearched => List == GameList.All && Ownership.Included == GameOwnership.None && !Appraisals.IsActive;

    // Only a game in the library has been played, so wishlisted games would all end up last.
    private bool IsByLastPlayed => Ownership.Included != GameOwnership.None && !Ownership.Included.HasFlag(GameOwnership.Wishlisted);

    // The store search cannot apply these, or only roughly, so its count says nothing about how many games pass.
    private bool IsSiftedHere => Rating.IsActive || Release.IsActive || Price.IsActive;

    private DateOnly Today => DateOnly.FromDateTime(DateTime.Now);

    /// <inheritdoc />
    public Task Open(SteamSession session)
    {
        Close();
        this.session = session;
        return RefreshCommand.ExecuteAsync(null);
    }

    /// <inheritdoc />
    public void Close()
    {
        session = null;
        web = null;
        country = "US";
        areListsLoaded = false;
        isCountryKnown = false;
        isCacheRead = false;
        isRefreshing = false;
        storeTags = [];
        lifetime.Cancel();
        lifetime = new();
        RefreshCommand.Cancel();
        search.Cancel();
        CloseDetails();
        Page.Reset();
        Pager.IsBusy = false;
        Pager.Show(0, 0);
        entries.Clear();
        appraisals.Clear();
        areAppraisalsLoaded = false;
        kept.Clear();
        described.Clear();
        wishlistChanges.Clear();
        ignoreChanges.Clear();
        results = null;
        Games = [];
        List = GameList.All;
        NameFilter = string.Empty;
        Ownership.Reset();
        Tags.Reset();
        Traits.Reset();
        Appraisals.Reset();
        Rating.Reset();
        Release.Reset();
        Price.Reset();
        defaults = new();
        areDefaultsLoaded = false;
        DefaultsEditor = null;
        EditDefaultsCommand.NotifyCanExecuteChanged();
        CountFilters();
        AreFiltersOpen = true;
        CanRetry = false;
        SearchStatus = null;
        RefreshStatus = null;
        ErrorMessage = null;
        Summary = string.Empty;
        Recommendations.Reset();
    }

    /// <inheritdoc />
    public async Task Forget()
    {
        Close();
        try
        {
            await cache.Delete();
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            // The file holds no secrets, and is only ever shown to the account it is of.
        }
    }

    /// <inheritdoc />
    public string? TagName(int tagId)
        => Tags.Name(tagId);

    /// <inheritdoc />
    public Task ToggleWishlist(IGameEntry entry)
    {
        bool target = !entry.IsWishlisted;
        return Change(
            entry,
            (signIn, cancellation) => account.SetWishlisted(signIn, entry.AppId, target, cancellation),
            () =>
            {
                wishlistChanges[entry.AppId] = target;
                entry.IsWishlisted = target;
            });
    }

    /// <inheritdoc />
    public async Task ToggleIgnore(IGameEntry entry)
    {
        SteamSession? current = session;
        bool target = !entry.IsIgnored;

        // Ignoring a game says it is not liked, unless the user has already said what they think of it.
        if (await SetIgnored(entry, target) && target && entry.Appraisal is null && session == current)
        {
            await Record(entry, Appraisal.Dislike);
        }
    }

    /// <inheritdoc />
    public async Task Appraise(IGameEntry entry, Appraisal? appraisal)
    {
        // Only what the user does here ignores a game: appraisals that are merely read change nothing on Steam.
        if (!await Record(entry, appraisal) || appraisal is not (Appraisal.Dislike or Appraisal.Hate) || entry.IsIgnored)
        {
            return;
        }

        if (IsEditable)
        {
            await SetIgnored(entry, true, "Appraised, but not ignored. ");
        }
        else
        {
            ErrorMessage = $"{entry.Name}: Appraised, but not ignored, as Steam cannot be changed yet. Ignore it from its menu later.";
        }
    }

    private Task<bool> SetIgnored(IGameEntry entry, bool isIgnored, string failure = "")
        => Change(
            entry,
            (signIn, cancellation) => account.SetIgnored(signIn, entry.AppId, isIgnored, cancellation),
            () =>
            {
                ignoreChanges[entry.AppId] = isIgnored;
                entry.IsIgnored = isIgnored;
            },
            failure);

    // Saves an appraisal and shows it, telling whether that was done for the account still signed in.
    private async Task<bool> Record(IGameEntry entry, Appraisal? appraisal)
    {
        if (session is not SteamSession current || !areAppraisalsLoaded)
        {
            return false;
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
            return false;
        }

        if (session != current)
        {
            return false;
        }

        if (appraisal is Appraisal value)
        {
            appraisals[entry.AppId] = value;
        }
        else
        {
            appraisals.Remove(entry.AppId);
        }

        // The row stays in a list filtered by appraisal until the user rebuilds it.
        kept.Add(entry.AppId);
        entry.Appraisal = appraisal;
        return true;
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
    GameOwnership IRecommendationHost.OwnershipOf(uint appId)
        => entries.TryGetValue(appId, out IGameEntry? entry) ? entry.Ownership : GameOwnership.None;

    /// <inheritdoc />
    IGameEntry IRecommendationHost.Entry(uint appId)
        => Entry(appId);

    /// <inheritdoc />
    void IGameActions.Open(IGameEntry entry)
    {
        details.Cancel();
        details = new();
        IGameDetails? previous = Details;
        Details = new GameDetails(entry, store, images, Tags, videos, country);
        previous?.Close();
        _ = Details.Load(details.Token);
    }

    partial void OnListChanged(GameList value)
    {
        OnPropertyChanged(nameof(IsSecondaryList));
        OnPropertyChanged(nameof(IsRecommendedList));
        OnPropertyChanged(nameof(Title));
    }

    partial void OnNameFilterChanged(string value)
        => Apply();

    // Tells whether the change was made.
    private async Task<bool> Change(IGameEntry entry, Func<WebSignIn, CancellationToken, Task> request, Action apply, string failure = "")
    {
        if (session is not SteamSession current || web is not WebSignIn signIn)
        {
            return false;
        }

        CancellationToken cancellation = lifetime.Token;
        ErrorMessage = null;
        bool isMade = false;
        try
        {
            // The entry only changes once the store has accepted, so it never shows a change that was not made.
            await request(signIn, cancellation);
            cancellation.ThrowIfCancellationRequested();

            // Its row then stays until the user rebuilds the list, even while a refresh is bringing the list up to date.
            kept.Add(entry.AppId);
            apply();
            isMade = true;
            await Save(current, cancellation);
        }
        catch (OperationCanceledException) when (cancellation.IsCancellationRequested)
        {
        }
        catch (SteamStoreException exception)
        {
            ErrorMessage = $"{entry.Name}: {failure}{exception.Message}";
        }

        return isMade;
    }

    private async Task Refresh(CancellationToken cancellation = default)
    {
        if (session is not SteamSession current)
        {
            return;
        }

        List<string> problems = [];
        ErrorMessage = null;
        RefreshStatus = "Refreshing...";
        isRefreshing = true;
        described.Clear();
        try
        {
            // First, so that a list is already filtered when it first has games.
            await ReadDefaults(current, problems, cancellation);
            await ReadAppraisals(current, problems, cancellation);
            await ReadCache(current, cancellation);
            await ReadSteam(current, problems, cancellation);
            await Save(current, cancellation);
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

        // An abandoned refresh can still fail in other ways, and must not touch what has replaced it.
        if (cancellation.IsCancellationRequested)
        {
            return;
        }

        isRefreshing = false;
        RefreshStatus = null;
        Sync();

        // Neither of these may come after the problems are shown, since starting a search clears what is shown.
        AllowSearching();
        CompleteSearch();
        if (problems.Count > 0)
        {
            ErrorMessage = string.Join(" ", problems.Distinct());
        }
    }

    // Read once per account, so that a refresh leaves the filters as the user has them.
    private async Task ReadDefaults(SteamSession current, List<string> problems, CancellationToken cancellation = default)
    {
        if (areDefaultsLoaded)
        {
            return;
        }

        try
        {
            FilterDefaults saved = await defaultsStore.Load(current.AccountName, cancellation);
            cancellation.ThrowIfCancellationRequested();
            defaults = saved;
            areDefaultsLoaded = true;
            EditDefaultsCommand.NotifyCanExecuteChanged();

            // Filters chosen while the defaults could not be read are the user's, and stay.
            if (HasChosenFilters || saved.IsEmpty)
            {
                CountFilters();
            }
            else
            {
                ResetFilters();
            }
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or InvalidDataException)
        {
            problems.Add($"Your default filters could not be read. {exception.Message}");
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

            Recommendations.Reconsider();
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or InvalidDataException)
        {
            problems.Add($"Your appraisals could not be read. {exception.Message}");
        }
    }

    // Shows what was last read, once per account, while Steam is still being asked.
    private async Task ReadCache(SteamSession current, CancellationToken cancellation = default)
    {
        if (isCacheRead)
        {
            return;
        }

        LibrarySnapshot? saved = await cache.Load(current.AccountName, cancellation);
        cancellation.ThrowIfCancellationRequested();
        isCacheRead = true;
        if (saved is null)
        {
            return;
        }

        country = saved.Country;
        foreach (OwnedGame game in saved.Games)
        {
            Entry(game.AppId).Owned = game;
        }

        foreach (StoreGame game in saved.Info)
        {
            Entry(game.AppId).Info = game;
        }

        if (saved.Lists is AccountLists lists)
        {
            ShowLists([.. lists.Wishlist], [.. lists.Ignored]);
        }

        if (saved.Tags.Count > 0)
        {
            ShowTags(saved.Tags);
        }

        Sync();
        AllowSearching();
    }

    private async Task Save(SteamSession current, CancellationToken cancellation = default)
    {
        LibrarySnapshot snapshot = new()
        {
            Account = current.AccountName,
            Country = country,
            Games = entries.Values.Select(x => x.Owned).OfType<OwnedGame>().ToList(),
            Lists = areListsLoaded
                ? new()
                {
                    Wishlist = entries.Values.Where(x => x.IsWishlisted).Select(x => x.AppId).ToList(),
                    Ignored = entries.Values.Where(x => x.IsIgnored).Select(x => x.AppId).ToList()
                }
                : null,
            Info = entries.Values.Where(IsTracked).Select(x => x.Info).OfType<StoreGame>().ToList(),
            Tags = storeTags
        };
        try
        {
            await cache.Save(snapshot, cancellation);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            // Only a copy of what Steam has: losing it costs no more than a slower start.
        }
    }

    // The games Steam reports first are shown, and the store read about them, while the slower lookups carry on.
    private async Task ReadSteam(SteamSession current, List<string> problems, CancellationToken cancellation = default)
    {
        Progress<string> progress = new(stage =>
        {
            // Reports are posted, so one can arrive after the refresh has already ended.
            if (!cancellation.IsCancellationRequested && isRefreshing)
            {
                RefreshStatus = stage;
            }
        });
        Task? reading = null;
        try
        {
            SteamSignIn signIn = await library.Resume(
                current,
                progress,
                early =>
                {
                    if (!cancellation.IsCancellationRequested)
                    {
                        Receive(early, false);
                        reading = ReadStore(problems, cancellation);
                    }
                },
                cancellation);
            cancellation.ThrowIfCancellationRequested();
            if (signIn.Problem is not null)
            {
                problems.Add(signIn.Problem);
            }

            Receive(signIn, signIn.Problem is null);
            reading ??= ReadStore(problems, cancellation);
        }
        finally
        {
            if (reading is not null)
            {
                await reading;
            }
        }

        // The slower lookups may have found games after the information was read.
        await ReadInfo(problems, cancellation);
    }

    // Games are only removed when all of the library was read, or a failed lookup would drop the games it finds.
    private void Receive(SteamSignIn signIn, bool isComplete)
    {
        web = signIn.Web ?? web;
        country = signIn.Country;
        foreach (OwnedGame game in signIn.Games)
        {
            Entry(game.AppId).Owned = game;
        }

        if (isComplete)
        {
            HashSet<uint> held = [.. signIn.Games.Select(x => x.AppId)];
            foreach (IGameEntry entry in entries.Values.Where(x => !held.Contains(x.AppId)))
            {
                entry.Owned = null;
            }
        }

        SetEditable();
        Sync();
        AllowSearching();
    }

    private async Task ReadStore(List<string> problems, CancellationToken cancellation = default)
    {
        await ReadTags(problems, cancellation);
        await ReadLists(problems, cancellation);
        await ReadInfo(problems, cancellation);
    }

    private async Task ReadTags(List<string> problems, CancellationToken cancellation = default)
    {
        try
        {
            IReadOnlyList<StoreTag> tags = await store.GetTags(cancellation);
            cancellation.ThrowIfCancellationRequested();
            ShowTags(tags);
        }
        catch (SteamStoreException exception)
        {
            problems.Add(exception.Message);
        }
    }

    private void ShowTags(IReadOnlyList<StoreTag> tags)
    {
        storeTags = tags;
        Tags.SetTags(tags);
        DefaultsEditor?.Tags.SetTags(tags);
        foreach (IGameEntry entry in entries.Values)
        {
            entry.RefreshTags();
        }
    }

    private async Task ReadLists(List<string> problems, CancellationToken cancellation = default)
    {
        if (web is null)
        {
            problems.Add("The wishlist and ignored games are unavailable: Steam did not issue a web sign in.");
            return;
        }

        // The answer may predate changes made while waiting for it, so those are noted and applied over it.
        wishlistChanges.Clear();
        ignoreChanges.Clear();
        try
        {
            AccountLists lists = await account.GetLists(web, cancellation);
            cancellation.ThrowIfCancellationRequested();
            ShowLists(Overlay(lists.Wishlist, wishlistChanges), Overlay(lists.Ignored, ignoreChanges));
            Sync();
        }
        catch (SteamStoreException exception)
        {
            problems.Add(exception.Message);
        }
    }

    private HashSet<uint> Overlay(IReadOnlyList<uint> read, Dictionary<uint, bool> changes)
    {
        HashSet<uint> listed = [.. read];
        foreach ((uint appId, bool isListed) in changes)
        {
            if (isListed)
            {
                listed.Add(appId);
            }
            else
            {
                listed.Remove(appId);
            }
        }

        return listed;
    }

    private void ShowLists(HashSet<uint> wishlist, HashSet<uint> ignored)
    {
        foreach (uint appId in wishlist.Union(ignored))
        {
            Entry(appId);
        }

        foreach (IGameEntry entry in entries.Values)
        {
            entry.IsWishlisted = wishlist.Contains(entry.AppId);
            entry.IsIgnored = ignored.Contains(entry.AppId);
        }

        areListsLoaded = true;
        SetEditable();
    }

    private async Task ReadInfo(List<string> problems, CancellationToken cancellation = default)
    {
        // Games without even a name go first, since lists leave them out until they have been asked about.
        uint[] appIds = entries.Values
            .Where(x => IsTracked(x) && !described.Contains(x.AppId))
            .OrderBy(x => x.Info is not null || x.Owned is not null)
            .Select(x => x.AppId)
            .ToArray();
        int done = 0;
        try
        {
            foreach (uint[] batch in appIds.Chunk(infoBatchSize))
            {
                RefreshStatus = $"Loading game information, {done} of {appIds.Length}...";
                IReadOnlyList<StoreGame> games = await store.GetGames(batch, country, cancellation);
                cancellation.ThrowIfCancellationRequested();
                foreach (StoreGame game in games)
                {
                    Entry(game.AppId).Info = game;
                }

                described.UnionWith(batch);
                done += batch.Length;
                Sync();
            }

            if (appIds.Length > 0)
            {
                // Slower lookups may still be under way, so the status must not stay on the last batch.
                RefreshStatus = "Refreshing...";
            }
        }
        catch (SteamStoreException exception)
        {
            // The rest are not asked about again until the next refresh, and are listed with what is known of them.
            described.UnionWith(appIds);
            problems.Add(exception.Message);
        }
    }

    private bool IsTracked(IGameEntry entry)
        => entry.IsOwned || entry.IsWishlisted || entry.IsIgnored || entry.Appraisal is not null;

    private IGameEntry Entry(uint appId)
    {
        if (!entries.TryGetValue(appId, out IGameEntry? entry))
        {
            entry = new GameEntry(appId, this)
            {
                CanEdit = IsEditable,
                CanAppraise = areAppraisalsLoaded,
                Appraisal = appraisals.TryGetValue(appId, out Appraisal appraisal) ? appraisal : null
            };
            entries.Add(appId, entry);
        }

        return entry;
    }

    private void SetEditable()
    {
        foreach (IGameEntry entry in entries.Values)
        {
            entry.CanEdit = IsEditable;
        }
    }

    private void Show(GameList list)
    {
        CloseDefaults();
        CloseDetails();
        if (List == list)
        {
            return;
        }

        StopSearch();
        ErrorMessage = null;
        List = list;
        if (list == GameList.Recommended)
        {
            Summary = string.Empty;
        }
        else if (!IsSearched)
        {
            Rebuild();
        }
        else if (results is not null)
        {
            // Returning to results that still fit the filters, less what is ignored by now.
            kept.Clear();
            Games = Showable([]);
            SummarizeAll();
            ShowPage(0, true);
            if (IsShort(0))
            {
                StartSearch(true, 0, TimeSpan.Zero);
            }
        }
        else
        {
            StartSearch(false, 0, TimeSpan.Zero);
        }
    }

    private void ClearFilters()
    {
        new FilterDefaults().ApplyTo(this);
        Apply();
    }

    private void ResetFilters()
    {
        defaults.ApplyTo(this);
        Apply();
    }

    private void EditDefaults()
    {
        if (session is not SteamSession current || !areDefaultsLoaded || DefaultsEditor is not null)
        {
            return;
        }

        CloseDetails();
        DefaultsEditor = new DefaultsEditor(defaults, storeTags, x => SaveDefaults(current, x), CloseDefaults);
    }

    private async Task SaveDefaults(SteamSession current, FilterDefaults chosen)
    {
        // Not canceled by signing out: what the user has chosen should be kept.
        await defaultsStore.Save(current.AccountName, chosen);
        if (session != current)
        {
            return;
        }

        defaults = chosen;
        CloseDefaults();

        // Filtering anew goes back to the first page, which is not worth it when nothing would change.
        if (defaults.IsChosenIn(this))
        {
            CountFilters();
        }
        else
        {
            ResetFilters();
        }
    }

    private void CloseDefaults()
        => DefaultsEditor = null;

    private void CountFilters()
    {
        OnPropertyChanged(nameof(ChosenFilterCount));
        OnPropertyChanged(nameof(HasChosenFilters));
        OnPropertyChanged(nameof(Title));
        ResetFiltersCommand.NotifyCanExecuteChanged();
    }

    private void Apply()
    {
        CountFilters();
        if (session is null)
        {
            return;
        }

        // Results found with other filters are stale.
        results = null;
        Recommendations.MarkStale();
        if (IsSearched)
        {
            StartSearch(false, 0, searchDelay);
        }
        else
        {
            // What was being searched for in the store, and why that failed, no longer applies. Other problems still do.
            bool hasSearchFailed = CanRetry;
            StopSearch();
            if (hasSearchFailed)
            {
                ErrorMessage = null;
            }

            Rebuild();
        }
    }

    // For what the user asks to see: from the first page, without the games that were kept in the list before.
    private void Rebuild()
    {
        kept.Clear();
        if (IsSearched || List == GameList.Recommended)
        {
            return;
        }

        (List<IGameEntry> shown, int total) = Arrange([]);
        Games = shown;
        Summarize(shown.Count, total);
        ShowPage(0, true);
    }

    // For what arrives by itself: the user stays on their page, and its cards are changed in place.
    private void Sync()
    {
        if (List == GameList.Recommended)
        {
            return;
        }

        HashSet<IGameEntry> staying = [.. Games.Where(x => kept.Contains(x.AppId))];
        if (!IsSearched)
        {
            (List<IGameEntry> shown, int total) = Arrange(staying);
            Games = shown;
            Summarize(shown.Count, total);
            ShowPage(Pager.Page, false);
        }
        else if (results is not null)
        {
            Games = Showable(staying);
            SummarizeAll();
            ShowPage(LastFilled(Pager.Page), false);
        }
    }

    private (List<IGameEntry> Shown, int Total) Arrange(HashSet<IGameEntry> staying)
    {
        List<IGameEntry> members = entries.Values
            .Where(x => staying.Contains(x) || (IsMember(x)
                && (!isRefreshing || x.Info is not null || x.Owned is not null || described.Contains(x.AppId))))
            .ToList();
        string name = NameFilter.Trim();
        IEnumerable<IGameEntry> matches = members.Where(x => staying.Contains(x)
            || (x.Name.Contains(name, StringComparison.CurrentCultureIgnoreCase) && (List == GameList.Ignored || Ownership.Matches(x.Ownership)) && Tags.Matches(x.Info?.TagIds ?? [])
                && Traits.Matches(x.Info?.Traits ?? GameTraits.None) && Appraisals.Value.Contains(x.Appraisal) && PassesRanges(x.Info)));
        IOrderedEnumerable<IGameEntry> ordered = List == GameList.Ignored
            ? matches.OrderBy(x => x.Name, StringComparer.CurrentCultureIgnoreCase)
            : IsByLastPlayed
                ? matches.OrderByDescending(x => x.Owned?.LastPlayed ?? DateTimeOffset.MinValue)
                : matches.OrderByDescending(x => x.Info?.RatingScore ?? -1);
        return (ordered.ThenBy(x => x.Name, StringComparer.CurrentCultureIgnoreCase).ToList(), members.Count);
    }

    // What a list kept here is drawn from, before the rest of the filters. Games asked for by how they belong to the account
    // are shown even if ignored, and games asked for by appraisal alone are not. The ignored games are listed however they
    // belong, since few belong at all and the list would else mostly come up empty.
    private bool IsMember(IGameEntry entry)
        => List == GameList.Ignored ? entry.IsIgnored
            : Ownership.Included != GameOwnership.None ? Ownership.Matches(entry.Ownership)
            : entry.Appraisal is not null && !entry.IsIgnored;

    private bool PassesRanges(StoreGame? game)
        => Rating.Value.Contains(game?.ReviewPercent) && Release.Value.Contains(game, Today) && Price.Value.Contains(game?.Price);

    // What of the store's matches is shown. Decided here and now, since what belongs to the account can arrive after them.
    private List<IGameEntry> Showable(HashSet<IGameEntry> staying)
        => (results ?? []).Where(x => (!x.IsIgnored && Ownership.Matches(x.Ownership)) || staying.Contains(x)).ToList();

    private void ShowPage(int page, bool isTurned)
    {
        // The store's further matches count towards the pages although they have not been read. How many of them pass what
        // is sifted here is unknown, so then only one further page is offered.
        int unread = !IsSearched || nextStart >= allTotal ? 0 : IsSiftedHere ? 1 : allTotal - nextStart;
        Pager.Show(page, Games.Count + unread);
        Page.Show(Games.Skip(Pager.Page * Pager.PageSize).Take(Pager.PageSize).Select(x => (x, string.Empty)).ToList(), country, isTurned);
    }

    private void Turn(int page)
    {
        if (IsSearched)
        {
            StopSearch();
            ErrorMessage = null;
            if (IsShort(page))
            {
                StartSearch(true, page, TimeSpan.Zero);
                return;
            }
        }

        ShowPage(page, true);
    }

    // Whether the store has to be read further before a page of its games can be filled.
    private bool IsShort(int page)
        => nextStart < allTotal && Showable([]).Count < (page + 1) * Pager.PageSize;

    // The given page, or the last one with games on it if that is earlier.
    private int LastFilled(int page)
        => Math.Min(page, Math.Max(0, Games.Count - 1) / Pager.PageSize);

    private void Summarize(int shown, int total)
    {
        string noun = total == 1 ? "game" : "games";
        Summary = shown == total ? $"{total} {noun}" : $"{shown} of {total} {noun}";
    }

    // The store's count includes games with excluded traits or ownership, which only this machine leaves out.
    private void SummarizeAll()
    {
        if (IsSiftedHere)
        {
            string found = Games.Count == 1 ? "game" : "games";
            Summary = string.Create(CultureInfo.InvariantCulture, $"{Games.Count:N0} {(nextStart < allTotal ? "found so far" : found)}");
            return;
        }

        bool isOverstated = Traits.Excluded != GameTraits.None || Ownership.Excluded != GameOwnership.None;
        string prefix = isOverstated && allTotal > 0 ? "Up to " : string.Empty;
        Summary = string.Create(CultureInfo.InvariantCulture, $"{prefix}{allTotal:N0} {(allTotal == 1 ? "game" : "games")}");
    }

    private void Retry()
    {
        if (CanRetry)
        {
            StartSearch(results is not null, wantedPage, TimeSpan.Zero);
        }
    }

    private void StopSearch()
    {
        // Cleared here and not by the canceled search, which may resume only after what comes next.
        if (!Searching.IsCompleted)
        {
            search.Cancel();
            SearchStatus = null;
        }

        Pager.IsBusy = false;
        CanRetry = false;
    }

    private void StartSearch(bool isFurther, int page, TimeSpan delay)
    {
        search.Cancel();
        search = new();
        ErrorMessage = null;
        CanRetry = false;
        if (!isFurther)
        {
            results = null;
            kept.Clear();
            nextStart = 0;
            allTotal = 0;
            Games = [];
            Summary = string.Empty;
            ShowPage(0, true);
        }

        // The store is viewed from the account's country, so until that is known the search waits.
        if (!isCountryKnown)
        {
            return;
        }

        Pager.IsBusy = true;
        Searching = Search(page, delay, search.Token);
    }

    // Starts the search that was waiting for the country, once it is known or there is no more hope of learning it.
    private void AllowSearching()
    {
        if (isCountryKnown)
        {
            return;
        }

        isCountryKnown = true;
        if (IsSearched)
        {
            StartSearch(false, 0, TimeSpan.Zero);
        }
    }

    // For the end of a refresh, which may have shown that games of a finished search are to be left out, or may mean that
    // a search which found nothing at all for a failure would now succeed.
    private void CompleteSearch()
    {
        if (!IsSearched || !Searching.IsCompleted)
        {
            return;
        }

        if (results is null)
        {
            StartSearch(false, 0, TimeSpan.Zero);
        }
        else if (!CanRetry && IsShort(Pager.Page))
        {
            StartSearch(true, Pager.Page, TimeSpan.Zero);
        }
    }

    private async Task Search(int page, TimeSpan delay, CancellationToken cancellation = default)
    {
        SearchStatus = "Searching the store...";
        int shown = page;
        int requests = 0;
        try
        {
            await Task.Delay(delay, cancellation);

            // Some games are left out here, so filling the page can take more than one request.
            do
            {
                StoreSearchQuery query = Query();
                StoreSearchPage found = await store.Search(query, cancellation);
                Dictionary<uint, StoreGame> info = (await store.GetGames(found.AppIds, country, cancellation)).ToDictionary(x => x.AppId);
                cancellation.ThrowIfCancellationRequested();
                results ??= [];
                foreach (uint appId in found.AppIds)
                {
                    IGameEntry entry = Entry(appId);
                    entry.Info = info.GetValueOrDefault(appId) ?? entry.Info;

                    // The store can repeat a game on a later request when ratings move in between.
                    if (!results.Contains(entry) && !Traits.Excludes(entry.Info?.Traits ?? GameTraits.None) && PassesRanges(entry.Info))
                    {
                        results.Add(entry);
                    }
                }

                allTotal = found.Total;
                nextStart = found.AppIds.Count > 0 && !IsPastWindow(query, found.AppIds, info) ? nextStart + query.Count : allTotal;
            }
            while (IsShort(page) && ++requests < searchLimit);

            if (IsShort(page))
            {
                OfferRetry(page, string.Create(CultureInfo.InvariantCulture, $"Search further ({nextStart:N0} of {allTotal:N0} searched)"));
            }
        }
        catch (OperationCanceledException) when (cancellation.IsCancellationRequested)
        {
            // Whatever canceled this decides what the status says next.
            return;
        }
        catch (SteamStoreException exception)
        {
            ErrorMessage = exception.Message;
            OfferRetry(page, "Try again");
            shown = Pager.Page;
        }

        SearchStatus = null;
        Pager.IsBusy = false;
        if (results is not null)
        {
            Games = Showable([.. Games.Where(x => kept.Contains(x.AppId))]);
            SummarizeAll();
            shown = LastFilled(shown);
            ShowPage(shown, shown != Pager.Page);
        }
    }

    private StoreSearchQuery Query()
        => new()
        {
            Term = NameFilter.Trim(),
            IncludedTags = Tags.Included,
            ExcludedTags = Tags.Excluded,
            RequiredTraits = Traits.Included,
            MaximumPrice = Price.Value.Maximum,
            Order = Release.Value.SearchOrder(Today),
            Start = nextStart,
            Count = IsSiftedHere ? searchSizeSifted : searchSize,
            Country = country
        };

    // Newest first, a page of games all released before the window leaves nothing further on that could be in it.
    private bool IsPastWindow(StoreSearchQuery query, IReadOnlyList<uint> appIds, Dictionary<uint, StoreGame> info)
    {
        if (query.Order != StoreSearchOrder.Newest || Release.Value.Start(Today) is not DateOnly start)
        {
            return false;
        }

        List<DateTimeOffset> released = appIds.Select(x => info.GetValueOrDefault(x)?.ReleaseDate).OfType<DateTimeOffset>().ToList();
        return released.Count > 0 && released.All(x => DateOnly.FromDateTime(x.LocalDateTime) < start);
    }

    private void OfferRetry(int page, string text)
    {
        wantedPage = page;
        RetryText = text;
        CanRetry = true;
    }

    private void CloseDetails()
    {
        details.Cancel();
        IGameDetails? closing = Details;
        Details = null;
        closing?.Close();
    }
}
