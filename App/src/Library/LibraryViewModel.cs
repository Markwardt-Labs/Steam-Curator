namespace Markwardt.SteamCurator;

/// <summary>The state behind the lists of games of a signed in account.</summary>
internal interface ILibraryViewModel : INotifyPropertyChanged, IFilterChoices
{
    /// <summary>Raised, with a message for the user, when Steam no longer accepts the saved session.</summary>
    event Action<string>? SessionRejected;

    /// <summary>Gets the list being shown.</summary>
    GameList List { get; }

    /// <summary>Gets whether the recommendations are shown.</summary>
    bool IsRecommendedList { get; }

    /// <summary>Gets the recommendation screen, which has filters of its own.</summary>
    IRecommendations Recommendations { get; }

    /// <summary>Gets or sets the text that game names must contain.</summary>
    string NameFilter { get; set; }

    /// <summary>Gets the question being asked about a view, or null.</summary>
    IViewPrompt? Prompt { get; }

    /// <summary>
    /// Gets how many tags, traits and kinds of ownership are chosen, counting each other filter in use, the name among
    /// them, as one more. While the recommendations are shown, how many of their tags and traits are chosen.
    /// </summary>
    int ChosenFilterCount { get; }

    /// <summary>Gets whether anything is filtered by.</summary>
    bool HasChosenFilters { get; }

    /// <summary>Gets whether the filter sidebar is open rather than collapsed.</summary>
    bool AreFiltersOpen { get; }

    /// <summary>
    /// Gets or sets whether the cards of the shown list give their games' details, rather than only their posters. The
    /// recommendations have a switch of their own, which starts on and is no view's. For the library, views keep it,
    /// though it is no filter.
    /// </summary>
    bool IsDetailed { get; set; }

    /// <summary>
    /// Gets the games of the shown list that pass the filters, in the list's order. For games of the store, those read so far.
    /// </summary>
    IReadOnlyList<IGameEntry> Games { get; }

    /// <summary>Gets the cards of those of <see cref="Games"/> loaded so far.</summary>
    ICardPage Page { get; }

    /// <summary>Gets what is being loaded or searched for in the background, or null when nothing is.</summary>
    string? Status { get; }

    /// <summary>Gets whether what <see cref="Status"/> tells of is under way, rather than waiting on something.</summary>
    bool IsStatusBusy { get; }

    /// <summary>Gets how much there is to do of what <see cref="Status"/> counts, or zero if it counts nothing.</summary>
    int StatusTotal { get; }

    /// <summary>Gets how much of <see cref="StatusTotal"/> is done.</summary>
    int StatusDone { get; }

    /// <summary>Gets what last went wrong.</summary>
    string? ErrorMessage { get; }

    /// <summary>Gets whether reading the store stopped short and can be continued.</summary>
    bool CanRetry { get; }

    /// <summary>Gets the label of the button that continues it.</summary>
    string RetryText { get; }

    /// <summary>Gets the open information screen, or null when a list is shown.</summary>
    IGameDetails? Details { get; }

    /// <summary>Gets the box where the user appraises a game and writes about it, or null while it is not open.</summary>
    IAppraisalEditor? Appraising { get; }

    /// <summary>Gets the screen where descriptors are set up, or null while it is not open.</summary>
    IDescriptorScreen? Taste { get; }

    /// <summary>Gets the views that keep sets of filters.</summary>
    INamedSettings Views { get; }

    /// <summary>Gets or sets whether a game's information screen opens on its details tab rather than its overview. It is kept for the account.</summary>
    bool OpensOnDetails { get; set; }

    /// <summary>Gets whether the settings screen is shown.</summary>
    bool IsSettingsShown { get; }

    /// <summary>Gets whether a list is shown, rather than another screen over it.</summary>
    bool IsBrowsing { get; }

    /// <summary>Gets the names of the screens that lead to the one shown, from the games on, which the title bar shows.</summary>
    string Breadcrumb { get; }

    /// <summary>Gets whether a screen other than the games is shown.</summary>
    bool CanGoBack { get; }

    /// <summary>Gets the latest search of the store, completed when none is under way.</summary>
    Task Searching { get; }

    /// <summary>Gets the command that opens or collapses the filter sidebar.</summary>
    IRelayCommand ToggleFiltersCommand { get; }

    /// <summary>Gets the command that shows a list.</summary>
    IRelayCommand<GameList> ShowCommand { get; }

    /// <summary>Gets the command that goes back one screen: from a game's information to its list, and otherwise to the games.</summary>
    IRelayCommand BackCommand { get; }

    /// <summary>Gets the command that rereads the owned, wishlisted and ignored games, changing the lists as answers arrive.</summary>
    IAsyncRelayCommand RefreshCommand { get; }

    /// <summary>Gets the command that tries again what <see cref="CanRetry"/> refers to.</summary>
    IRelayCommand RetryCommand { get; }

    /// <summary>Gets the command that returns from an information screen to the list.</summary>
    IRelayCommand CloseDetailsCommand { get; }

    /// <summary>Gets the command that opens the screen where descriptors are set up.</summary>
    IRelayCommand ShowTasteCommand { get; }

    /// <summary>Gets the command that opens the settings screen.</summary>
    IRelayCommand ShowSettingsCommand { get; }

    /// <summary>Starts showing an account: what was last read of it at once, then what Steam answers as it arrives.</summary>
    /// <param name="session">The session, used to read from Steam.</param>
    /// <returns>A task that completes when the lists are loaded.</returns>
    Task Open(SteamSession session);

    /// <summary>Abandons all work and forgets the account, leaving what is saved of it on this machine.</summary>
    void Close();

    /// <summary>
    /// Tells that the window has come to the front again. If the user has since looked at the store page of a game that is not owned, the
    /// games Steam says are owned are read to see whether it was bought, and a purchase is shown on its game's entry at once.
    /// </summary>
    void Reactivate();
}

/// <inheritdoc cref="ILibraryViewModel" />
internal sealed partial class LibraryViewModel : ObservableObject, ILibraryViewModel, IGameActions, IRecommendationHost, IViewHost
{
    private readonly string noWebSignIn = "The wishlist and ignored games are unavailable: Steam did not issue a web sign in.";
    private readonly ISteamLibrary library;
    private readonly ISteamStore store;
    private readonly ISteamAccount account;
    private readonly IImageLoader images;
    private readonly IAppraisalStore appraisalStore;
    private readonly ITrackedStore trackedStore;
    private readonly IDismissalStore dismissalStore;
    private readonly IPreferenceStore preferenceStore;
    private readonly ILibraryCache cache;
    private readonly IAccountDatabases databases;
    private readonly IDescriptorService descriptors;
    private readonly ICardCache cardCache;
    private readonly TimeProvider clock;
    private readonly IGameSizes sizes;
    private readonly IImageLoader cardImages;
    private readonly TreeEvidenceBuilder evidenceBuilder = new();

    // One save at a time, so that an older picture of the lists never lands on a newer one.
    private readonly SemaphoreSlim saving = new(1, 1);
    private readonly IVideoPlayer videos;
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
    private readonly Dictionary<uint, Dismissal> dismissed = [];

    // The games of this machine that the shown search results are led by.
    private HashSet<IGameEntry> leading = [];

    // The games being ignored or no longer ignored on Steam, and what each is to come to, which the user can change meanwhile.
    private readonly HashSet<IGameEntry> following = [];
    private readonly Dictionary<IGameEntry, (bool IsIgnored, string Failure)> wanted = [];
    private readonly ISteamInstall install;
    private readonly ISteamLinks links;
    private readonly TimeSpan installInterval;
    private readonly IReadOnlyList<TimeSpan> purchaseRetries;
    private readonly TimeSpan purchaseWindow = TimeSpan.FromMinutes(10);
    private readonly HashSet<uint> unexplained = [];
    private DateTimeOffset? purchaseExpected;
    private bool isLibraryRead;
    private bool isLooking;
    private SteamInstallation installation = new();
    private bool areAppraisalsLoaded;
    private bool areTrackedLoaded;
    private bool arePreferencesLoaded;
    private readonly Dictionary<uint, Tracking> tracked = [];
    private bool isCountryKnown;
    private bool isCacheRead;
    private bool isRefreshing;
    private bool isOpening;
    private DateTimeOffset? refreshed;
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

    /// <summary>Initializes a new instance of the <see cref="LibraryViewModel"/> class.</summary>
    /// <param name="library">Reads the owned games.</param>
    /// <param name="store">Reads the store's catalog.</param>
    /// <param name="account">Reads and changes the wishlist and ignored games.</param>
    /// <param name="images">Downloads pictures.</param>
    /// <param name="appraisalStore">Keeps the user's appraisals.</param>
    /// <param name="recommender">Finds recommendations.</param>
    /// <param name="cache">Keeps the lists between runs.</param>
    /// <param name="videos">Plays the videos of an information screen.</param>
    /// <param name="viewStore">Keeps the user's views.</param>
    /// <param name="seedStore">Keeps the user's saved seeds.</param>
    /// <param name="trackedStore">Keeps the games the user tracks.</param>
    /// <param name="dismissalStore">Keeps the games the user has dismissed.</param>
    /// <param name="preferenceStore">Keeps the user's preferences.</param>
    /// <param name="install">Reads what Steam on this computer has installed and set.</param>
    /// <param name="links">Asks Steam on this computer to do things with a game.</param>
    /// <param name="databases">The accounts' databases, told which one is in use.</param>
    /// <param name="cardCache">Keeps what cards show between runs.</param>
    /// <param name="cardImages">Downloads the pictures of cards.</param>
    /// <param name="descriptors">Describes games by the descriptors of the AI.</param>
    /// <param name="searchDelay">How long a changed filter must rest before all games are searched again.</param>
    /// <param name="installInterval">How often Steam's files on this computer are read again.</param>
    /// <param name="purchaseRetries">How long to wait before each further look for a purchase that has not shown yet, five, fifteen and forty five seconds by default.</param>
    /// <param name="clock">Tells the day, which decides whether opening reads from Steam. The system's by default.</param>
    public LibraryViewModel(ISteamLibrary library, ISteamStore store, ISteamAccount account, IImageLoader images, IAppraisalStore appraisalStore, IRecommender recommender, ILibraryCache cache, IVideoPlayer videos, IViewStore viewStore, ISeedStore seedStore, ITrackedStore trackedStore, IDismissalStore dismissalStore, IPreferenceStore preferenceStore, ISteamInstall install, ISteamLinks links, IAccountDatabases databases, ICardCache cardCache, IImageLoader cardImages, IDescriptorService descriptors, TimeSpan searchDelay, TimeSpan installInterval, IReadOnlyList<TimeSpan>? purchaseRetries = null, TimeProvider? clock = null)
    {
        this.clock = clock ?? TimeProvider.System;
        this.library = library;
        this.store = store;
        this.account = account;
        this.images = images;
        this.appraisalStore = appraisalStore;
        this.trackedStore = trackedStore;
        this.dismissalStore = dismissalStore;
        this.preferenceStore = preferenceStore;
        this.install = install;
        this.links = links;
        this.cache = cache;
        this.databases = databases;
        this.descriptors = descriptors;
        this.videos = videos;
        this.cardCache = cardCache;
        this.cardImages = cardImages;
        this.searchDelay = searchDelay;
        this.installInterval = installInterval;
        this.purchaseRetries = purchaseRetries ?? [TimeSpan.FromSeconds(5), TimeSpan.FromSeconds(15), TimeSpan.FromSeconds(45)];
        Sort = new SortChoice();
        Sort.Changed += Apply;
        Ownership = new OwnershipFilter();
        Ownership.Changed += Apply;
        Tags = new TagFilter();
        Tags.Changed += Apply;
        Descriptors = new TagFilter();
        DescriptorSections = new DescriptorSections(Descriptors);
        Descriptors.Changed += Apply;
        descriptors.Changed += OnDescriptorsChanged;
        descriptors.Described += OnDescribed;
        descriptors.Evidence = GatherEvidence;
        descriptors.Appraised = x => appraisals.TryGetValue(x, out Appraisal appraisal) ? appraisal : null;
        Traits = new TraitFilter();
        Traits.Changed += Apply;
        Appraisals = new AppraisalFilter();
        Appraisals.Changed += Apply;
        Rating = new RatingFilter();
        Rating.Changed += Apply;
        ReviewCount = new ReviewCountFilter();
        ReviewCount.Changed += Apply;
        Release = new ReleaseFilter();
        Release.Changed += Apply;
        Price = new PriceFilter();
        Price.Changed += Apply;
        Discount = new DiscountFilter();
        Discount.Changed += Apply;
        ToggleFiltersCommand = new RelayCommand(() => AreFiltersOpen = !AreFiltersOpen);
        ShowCommand = new RelayCommand<GameList>(Show);
        BackCommand = new RelayCommand(() => Show(Details is null ? GameList.All : List));
        RefreshCommand = new AsyncRelayCommand(Refresh);
        RetryCommand = new RelayCommand(Retry);
        sizes = new GameSizes(library, new SizeCache(databases, TimeProvider.System));
        Page = new CardPage(store, cardImages, cardCache, sizes);
        Page.Rows.Refitted += () =>
        {
            if (List != GameList.Recommended)
            {
                Fill();
            }
        };
        Page.Rows.EndReached += More;
        CloseDetailsCommand = new RelayCommand(CloseDetails);
        ShowTasteCommand = new RelayCommand(ShowTaste);
        ShowSettingsCommand = new RelayCommand(ShowSettings);
        Recommendations = new Recommendations(this, recommender, store, cardImages, cardCache, descriptors, sizes, seedStore);
        Recommendations.PropertyChanged += OnRecommending;
        Recommendations.Seeds.Changed += CountFilters;
        Views = new NamedSettings<FilterSet>(new ViewKeeper(this, viewStore));
        Views.PropertyChanged += OnAsking;
        Recommendations.SavedSeeds.PropertyChanged += OnAsking;
    }

    /// <inheritdoc />
    public event Action<string>? SessionRejected;

    /// <inheritdoc />
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Breadcrumb), nameof(CanGoBack))]
    public partial GameList List { get; private set; }

    /// <inheritdoc />
    public bool IsRecommendedList => List == GameList.Recommended;

    /// <inheritdoc />
    public IRecommendations Recommendations { get; }

    /// <inheritdoc />
    bool IRecommendationHost.CanRecommend => areAppraisalsLoaded;

    /// <inheritdoc />
    string IRecommendationHost.Country => country;

    /// <inheritdoc />
    [ObservableProperty]
    public partial string NameFilter { get; set; } = string.Empty;

    /// <inheritdoc />
    public ISortChoice Sort { get; }

    /// <inheritdoc />
    public IOwnershipFilter Ownership { get; }

    /// <inheritdoc />
    public ITagFilter Tags { get; }

    /// <inheritdoc />
    public ITagFilter Descriptors { get; }

    /// <inheritdoc />
    public IDescriptorSections DescriptorSections { get; }

    /// <inheritdoc />
    public IViewPrompt? Prompt => Views.Prompt ?? Recommendations.SavedSeeds.Prompt;

    /// <inheritdoc />
    public ITraitFilter Traits { get; }

    /// <inheritdoc />
    public IAppraisalFilter Appraisals { get; }

    /// <inheritdoc />
    public IRangeFilter Rating { get; }

    /// <inheritdoc />
    public IRangeFilter ReviewCount { get; }

    /// <inheritdoc />
    public IReleaseFilter Release { get; }

    /// <inheritdoc />
    public IRangeFilter Price { get; }

    /// <inheritdoc />
    public IRangeFilter Discount { get; }

    /// <inheritdoc />
    public int ChosenFilterCount => IsRecommendedList
        ? Recommendations.Seeds.ChosenCount
        : ViewFilterCount + (string.IsNullOrWhiteSpace(NameFilter) ? 0 : 1);

    /// <inheritdoc />
    public bool HasChosenFilters => ChosenFilterCount > 0;

    /// <inheritdoc />
    bool IViewHost.HasViewChoices => ViewFilterCount > 0 || Sort.Value != GameSort.Default || !Page.IsDetailed;

    /// <inheritdoc />
    [ObservableProperty]
    public partial bool AreFiltersOpen { get; private set; } = true;

    /// <inheritdoc />
    [ObservableProperty]
    public partial bool OpensOnDetails { get; set; }

    /// <inheritdoc />
    public bool IsDetailed
    {
        get => IsRecommendedList ? Recommendations.Page.IsDetailed : Page.IsDetailed;
        set
        {
            if (IsRecommendedList)
            {
                Recommendations.Page.IsDetailed = value;
                OnPropertyChanged();
                return;
            }

            ((IViewHost)this).IsDetailed = value;
            Views.Reconsider();
        }
    }

    /// <inheritdoc />
    bool IViewHost.IsDetailed
    {
        get => Page.IsDetailed;
        set
        {
            Page.IsDetailed = value;
            if (!IsRecommendedList)
            {
                OnPropertyChanged(nameof(IsDetailed));
            }
        }
    }

    /// <inheritdoc />
    [ObservableProperty]
    public partial IReadOnlyList<IGameEntry> Games { get; private set; } = [];

    /// <inheritdoc />
    public ICardPage Page { get; }

    /// <inheritdoc />
    public string? Status => WorkStatus ?? SuggestingStatus ?? RecommendedStatus ?? DescribingStatus ?? WaitingStatus;

    /// <inheritdoc />
    public bool IsStatusBusy => (WorkStatus ?? SuggestingStatus) is not null || (RecommendedStatus is null ? DescribingStatus is not null : Recommendations.IsDescribing);

    /// <inheritdoc />
    public int StatusTotal => IsSuggestionCounted ? descriptors.Proposing!.Total : IsStatusCounted ? Recommendations.DescribingCount : 0;

    /// <inheritdoc />
    public int StatusDone => IsSuggestionCounted ? descriptors.Proposing!.Done : IsStatusCounted ? Recommendations.DescribedCount : 0;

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
    [NotifyPropertyChangedFor(nameof(IsBrowsing), nameof(Breadcrumb), nameof(CanGoBack))]
    public partial IGameDetails? Details { get; private set; }

    /// <inheritdoc />
    public INamedSettings Views { get; }

    /// <inheritdoc />
    [ObservableProperty]
    public partial IAppraisalEditor? Appraising { get; private set; }

    /// <inheritdoc />
    public bool IsBrowsing => Details is null && Taste is null && !IsSettingsShown;

    /// <inheritdoc />
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsBrowsing), nameof(Breadcrumb), nameof(CanGoBack))]
    public partial bool IsSettingsShown { get; private set; }

    /// <inheritdoc />
    public string Breadcrumb
        => string.Join(
            " > ",
            new[] { "Curator", IsRecommendedList ? "Recommend" : null, Taste is null ? null : "Taste", IsSettingsShown ? "Settings" : null, Details?.Entry.Name }
                .OfType<string>());

    /// <inheritdoc />
    public bool CanGoBack => IsRecommendedList || !IsBrowsing;

    /// <inheritdoc />
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsBrowsing), nameof(Breadcrumb), nameof(CanGoBack))]
    public partial IDescriptorScreen? Taste { get; private set; }

    /// <inheritdoc />
    public Task Searching { get; private set; } = Task.CompletedTask;

    /// <inheritdoc />
    public IRelayCommand ToggleFiltersCommand { get; }

    /// <inheritdoc />
    public IRelayCommand<GameList> ShowCommand { get; }

    /// <inheritdoc />
    public IRelayCommand BackCommand { get; }

    /// <inheritdoc />
    public IAsyncRelayCommand RefreshCommand { get; }

    /// <inheritdoc />
    public IRelayCommand RetryCommand { get; }

    /// <inheritdoc />
    public IRelayCommand CloseDetailsCommand { get; }

    /// <inheritdoc />
    public IRelayCommand ShowTasteCommand { get; }

    /// <inheritdoc />
    public IRelayCommand ShowSettingsCommand { get; }

    // Kept apart so that a search ending does not hide that a refresh is still under way, and the other way round.
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Status), nameof(IsStatusBusy), nameof(StatusTotal), nameof(StatusDone))]
    private partial string? SearchStatus { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Status), nameof(IsStatusBusy), nameof(StatusTotal), nameof(StatusDone))]
    private partial string? RefreshStatus { get; set; }

    private bool IsEditable => web is not null && areListsLoaded;

    private string? WorkStatus => SearchStatus ?? (Recommendations.IsSearching ? Recommendations.Status : null) ?? RefreshStatus;

    // How describing the games suggested is going, which is only of interest beside them.
    private string? RecommendedStatus => List == GameList.Recommended && Recommendations.DescribingText.Length > 0 ? Recommendations.DescribingText : null;

    private bool IsStatusCounted => WorkStatus is null && RecommendedStatus is not null && Recommendations.IsDescribing;

    private string? SuggestingStatus => Taste?.IsProposing != true ? null : descriptors.Proposing?.Stage switch
    {
        ProposalStage.Reading => "Reading your games...",
        ProposalStage.Checking => "Checking suggestions...",
        _ => "Suggesting changes..."
    };

    private bool IsSuggestionCounted => WorkStatus is null && Taste?.IsProposing == true && descriptors.Proposing is { Total: > 0 };

    // Notes being read and seeds being added to the tree are work without games being described.
    private string? DescribingStatus => !descriptors.IsRunning ? null
        : descriptors.RunningCount == 0 ? "Describing games..."
        : string.Create(CultureInfo.InvariantCulture, $"Describing {descriptors.RunningCount:N0}, {descriptors.WaitingCount:N0} waiting...");

    // Where describing is set up, what waits is of interest even while nothing runs.
    private string? WaitingStatus => Taste is null || descriptors.WaitingCount == 0 ? null
        : string.Create(CultureInfo.InvariantCulture, $"{descriptors.WaitingCount:N0} waiting{(descriptors.Tree.Descriptors.Count > 0 ? string.Empty : " for a tree")}");

    // What belongs to the account and appraisals are only known here, so games asked for by them are listed from what this
    // machine has. Everything else is searched for in the store.
    private bool IsSearched => List == GameList.All && Ownership.Included == GameOwnership.None && !Appraisals.IsActive && Descriptors.Included.Count == 0;

    // The store knows nothing of appraisals, tracking, playtime or what is installed, so a search ordered by any of them is led by the games this
    // machine knows them of, ahead of the store's matches.
    private bool IsLed => IsSearched && Sort.Value is GameSort.Appraisal or GameSort.Tracking or GameSort.LastPlayed or GameSort.Playtime or GameSort.Size or GameSort.Discount;

    // The filters a view keeps, which are all but the name.
    private int ViewFilterCount => Ownership.ChosenCount + Tags.ChosenCount + Descriptors.ChosenCount + Traits.ChosenCount
        + new[] { Appraisals.IsActive, Rating.IsActive, ReviewCount.IsActive, Release.IsActive, Price.IsActive, Discount.IsActive }.Count(x => x);

    // Only a game in the library has been played, so tracked games would all end up last.
    private bool IsByLastPlayed => IncludedKinds != GameOwnership.None
        && (IncludedKinds & (GameOwnership.Backburner | GameOwnership.Tracked | GameOwnership.Priority | GameOwnership.Dismissed)) == GameOwnership.None;

    // What is included but whether it is released, which does not say where a game stands with the account.
    private GameOwnership IncludedKinds => Ownership.Included & ~GameOwnership.Unreleased;

    // The store search cannot apply these, or only roughly, so its count says nothing about how many games pass.
    private bool IsSiftedHere => Rating.IsActive || ReviewCount.IsActive || Release.IsActive || Price.IsActive || Discount.IsActive;

    private DateOnly Today => DateOnly.FromDateTime(DateTime.Now);

    private bool IsRefreshedToday => refreshed is DateTimeOffset read && TimeZoneInfo.ConvertTime(read, clock.LocalTimeZone).Date == clock.GetLocalNow().Date;

    /// <inheritdoc />
    public Task Open(SteamSession session)
    {
        Close();
        this.session = session;
        databases.Use(session.AccountName);
        _ = Watch(session.AccountName, lifetime.Token);
        isOpening = true;
        return RefreshCommand.ExecuteAsync(null);
    }

    /// <inheritdoc />
    public void Close()
    {
        session = null;
        web = null;
        installation = new();
        country = "US";
        areListsLoaded = false;
        isCountryKnown = false;
        isCacheRead = false;
        isRefreshing = false;
        isOpening = false;
        refreshed = null;
        isLibraryRead = false;
        isLooking = false;
        purchaseExpected = null;
        unexplained.Clear();
        storeTags = [];
        lifetime.Cancel();
        lifetime = new();
        RefreshCommand.Cancel();
        search.Cancel();
        DismissAppraisal();
        CloseDetails();
        CloseTaste();
        IsSettingsShown = false;
        descriptors.Close();
        Page.Reset();
        sizes.Reset();
        entries.Clear();
        appraisals.Clear();
        areAppraisalsLoaded = false;
        areTrackedLoaded = false;
        arePreferencesLoaded = false;
        OpensOnDetails = false;
        tracked.Clear();
        dismissed.Clear();
        kept.Clear();
        described.Clear();
        wishlistChanges.Clear();
        ignoreChanges.Clear();
        following.Clear();
        wanted.Clear();
        results = null;
        Games = [];
        leading = [];
        List = GameList.All;
        NameFilter = string.Empty;
        Sort.Choose(GameSort.Default);
        Ownership.Reset();
        Tags.Reset();
        Descriptors.Reset();
        Traits.Reset();
        Appraisals.Reset();
        Rating.Reset();
        ReviewCount.Reset();
        Release.Reset();
        Price.Reset();
        Discount.Reset();
        Recommendations.Page.IsDetailed = true;
        ((IViewHost)this).IsDetailed = true;
        OnPropertyChanged(nameof(IsDetailed));
        Views.Reset();
        CountFilters();
        AreFiltersOpen = true;
        CanRetry = false;
        SearchStatus = null;
        RefreshStatus = null;
        ErrorMessage = null;
        Recommendations.Reset();
        databases.Close();
    }

    /// <inheritdoc />
    public string? TagName(int tagId)
        => Tags.Name(tagId);

    /// <inheritdoc />
    public async Task Track(IGameEntry entry, Tracking? tracking)
    {
        if (!IsEditable)
        {
            return;
        }

        await SetTracked(entry, tracking, tracking is null ? "Still tracked. " : entry.IsTracked ? "Tracking not changed. " : "Not tracked. ");

        // A game the user is interested in is no longer one they have dismissed.
        if (tracking is not null && entry.Tracking == tracking && entry.IsDismissed)
        {
            await Undismiss(entry, "Tracked, but still dismissed. ");
        }
    }

    // Tracks a game at a level or stops tracking it, with the wishlist changed first where it applies, since Steam may refuse that.
    private async Task SetTracked(IGameEntry entry, Tracking? target, string failure)
    {
        if (session is not SteamSession current || !areTrackedLoaded)
        {
            return;
        }

        bool wishlisted = target is not null && (entry.WishlistsWhenTracked || entry.IsWishlisted);
        if (wishlisted != entry.IsWishlisted && !IsEditable)
        {
            ErrorMessage = $"{entry.Name}: {failure}Steam cannot be changed yet.";
            return;
        }

        if (wishlisted != entry.IsWishlisted && (!await SetWishlisted(entry, wishlisted, failure) || entry.IsWishlisted != wishlisted))
        {
            return;
        }

        CancellationToken cancellation = lifetime.Token;
        try
        {
            await trackedStore.Set(current.AccountName, entry.AppId, target, cancellation);
            cancellation.ThrowIfCancellationRequested();
            kept.Add(entry.AppId);
            if (target is Tracking level)
            {
                tracked[entry.AppId] = level;
            }
            else
            {
                tracked.Remove(entry.AppId);
            }

            entry.SavedTracking = target;
            Sync();
        }
        catch (OperationCanceledException) when (cancellation.IsCancellationRequested)
        {
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or InvalidDataException)
        {
            ErrorMessage = $"{entry.Name}: {failure}{exception.Message}";
        }
    }

    // Has the store put a game on the wishlist or take it off, which is only done as part of tracking it.
    private Task<bool> SetWishlisted(IGameEntry entry, bool isWishlisted, string failure)
        => Change(
            entry,
            (signIn, cancellation) => account.SetWishlisted(signIn, entry.AppId, isWishlisted, cancellation),
            () =>
            {
                wishlistChanges[entry.AppId] = isWishlisted;
                entry.IsWishlisted = isWishlisted;
                Sync();
            },
            failure);

    private void OnRecommending(object? sender, PropertyChangedEventArgs args)
    {
        if (args.PropertyName is nameof(IRecommendations.IsSearching) or nameof(IRecommendations.Status) or nameof(IRecommendations.IsDescribing)
            or nameof(IRecommendations.DescribingText) or nameof(IRecommendations.DescribedCount) or nameof(IRecommendations.DescribingCount))
        {
            OnStatusChanged();
        }
    }

    private void OnAsking(object? sender, PropertyChangedEventArgs args)
    {
        if (args.PropertyName == nameof(Prompt))
        {
            OnPropertyChanged(nameof(Prompt));
        }
    }

    /// <inheritdoc />
    public async Task Appraise(IGameEntry entry, Appraisal? appraisal)
    {
        Appraisal? previous = entry.Appraisal;
        bool wasDismissed = entry.IsDismissed;

        // Only what the user does here changes what Steam ignores: appraisals that are merely read change nothing there. Dislike
        // and Hate ignore a game, and any other choice, the removal of one of those included, stops it. Removing no other
        // appraisal changes it, since a game ignored without one is dismissed. A dismissed game stays ignored whatever it is
        // appraised.
        bool? isIgnored = appraisal is Appraisal.Dislike or Appraisal.Hate || wasDismissed ? true
            : appraisal is not null || previous is Appraisal.Dislike or Appraisal.Hate ? false : null;

        // A game that was only dismissed by being ignored is saved as avoided, for the appraisal not to end that.
        if (wasDismissed && appraisal is not null && entry.SavedDismissal is null && !await SaveDismissal(entry, Dismissal.Avoided, "Not appraised. "))
        {
            return;
        }

        if (await Record(entry, appraisal) && isIgnored is bool wantsIgnored)
        {
            await FollowAppraisal(entry, wantsIgnored);
        }

        // An appraised game is no longer one the user is waiting to judge.
        if (appraisal is not null && entry.Appraisal == appraisal && entry.IsTracked)
        {
            string? earlier = ErrorMessage;
            await SetTracked(entry, null, "Appraised, but still tracked. ");
            ErrorMessage ??= earlier;
        }
    }

    /// <inheritdoc />
    public async Task ToggleDismissal(IGameEntry entry, Dismissal level)
    {
        if (!IsEditable || !areTrackedLoaded)
        {
            return;
        }

        string done = level.ToString().ToLowerInvariant();
        if (entry.Dismissal == level)
        {
            await Undismiss(entry, $"Still {done}. ");
            return;
        }

        await Dismiss(entry, level, $"Not {done}. ");
    }

    // Dismisses a game that is not, or changes how much, and has Steam ignore it.
    private async Task Dismiss(IGameEntry entry, Dismissal level, string failure)
    {
        // A game that is no interest is no longer one the user tracks.
        if (entry.IsTracked)
        {
            await SetTracked(entry, null, failure);
            if (entry.IsTracked)
            {
                return;
            }
        }

        // Saved first and Steam asked after: a game the store has no page for, which it will not ignore, can still be dismissed.
        if (await SaveDismissal(entry, level, failure) && !entry.IsIgnored)
        {
            await Settle(entry, true, $"{level} here, but Steam did not ignore it. ");
        }
    }

    // Brings a dismissed game back. Steam is asked first, unless the game's appraisal ignores it anyway. Without an appraisal,
    // being ignored is what makes a game dismissed, so it stays so if Steam refuses. With one, it is brought back regardless.
    private async Task Undismiss(IGameEntry entry, string failure)
    {
        if (entry.IsIgnored && entry.Appraisal is not (Appraisal.Dislike or Appraisal.Hate))
        {
            await Settle(entry, false, entry.Appraisal is null ? failure : "No longer dismissed, but Steam still ignores it. ");
            if (entry.IsIgnored && entry.Appraisal is null)
            {
                return;
            }
        }

        await SaveDismissal(entry, null, failure);
    }

    // Records how a game is dismissed, or that it is not, telling whether that holds when it returns.
    private async Task<bool> SaveDismissal(IGameEntry entry, Dismissal? level, string failure)
    {
        if (entry.SavedDismissal == level || session is not SteamSession current || !areTrackedLoaded)
        {
            return true;
        }

        CancellationToken cancellation = lifetime.Token;
        try
        {
            await dismissalStore.Set(current.AccountName, entry.AppId, level, cancellation);
            cancellation.ThrowIfCancellationRequested();
            kept.Add(entry.AppId);
            if (level is Dismissal saved)
            {
                dismissed[entry.AppId] = saved;
            }
            else
            {
                dismissed.Remove(entry.AppId);
            }

            entry.SavedDismissal = level;
            Sync();
            return true;
        }
        catch (OperationCanceledException) when (cancellation.IsCancellationRequested)
        {
            return false;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or InvalidDataException)
        {
            ErrorMessage = $"{entry.Name}: {failure}{exception.Message}";
            return false;
        }
    }

    private async Task FollowAppraisal(IGameEntry entry, bool isIgnored)
    {
        if (!IsEditable)
        {
            // Without the ignored games having been read, no game can be said not to be among them.
            if (!areListsLoaded || entry.IsIgnored != isIgnored)
            {
                string outcome = isIgnored ? "Appraised, but not ignored" : "Saved, but it may still be ignored";
                ErrorMessage = $"{entry.Name}: {outcome}, as Steam cannot be changed yet. Choose it again later.";
            }

            return;
        }

        await Settle(entry, isIgnored, isIgnored ? "Appraised, but not ignored. " : "Saved, but still ignored. ");
    }

    // Has Steam ignore a game or stop ignoring it. A game is changed one request at a time, and what it is to come to is
    // looked at again after each, since the user can ask otherwise while Steam is being asked.
    private async Task Settle(IGameEntry entry, bool isIgnored, string failure)
    {
        wanted[entry] = (isIgnored, failure);
        if (!following.Add(entry))
        {
            return;
        }

        SteamSession? current = session;
        try
        {
            while (session == current && wanted.TryGetValue(entry, out (bool IsIgnored, string Failure) goal) && entry.IsIgnored != goal.IsIgnored)
            {
                if (!await SetIgnored(entry, goal.IsIgnored, goal.Failure))
                {
                    break;
                }
            }
        }
        finally
        {
            following.Remove(entry);
            wanted.Remove(entry);
        }
    }

    private Task<bool> SetIgnored(IGameEntry entry, bool isIgnored, string failure)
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

        RankDescriptors();

        // The row stays in a list filtered by appraisal until the user rebuilds it.
        kept.Add(entry.AppId);
        entry.Appraisal = appraisal;
        Sync();

        // A game of the store is only saved once appraised, and is then to be listed at once at the next start.
        await SaveProgress();
        return session == current;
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
    IReadOnlyList<IGameEntry> IRecommendationHost.GetDismissed()
        => entries.Values.Where(x => x.IsDismissed && !x.IsPassed && x.Appraisal is null && x.Info is not null).ToList();

    /// <inheritdoc />
    IReadOnlyList<IGameEntry> IRecommendationHost.GetTracked()
        => entries.Values.Where(x => x.IsTracked && !x.IsDismissed && x.Appraisal is null && x.Info is not null).ToList();

    /// <inheritdoc />
    bool IRecommendationHost.IsExcluded(uint appId)
        => appraisals.ContainsKey(appId) || (entries.TryGetValue(appId, out IGameEntry? entry) && (entry.IsIgnored || entry.IsDismissed || entry.IsTracked));

    /// <inheritdoc />
    IReadOnlyList<IGameEntry> IRecommendationHost.FindGames(string term, int limit)
        => entries.Values
            .Where(x => (x.Info is not null || x.Owned is not null) && x.Name.Contains(term, StringComparison.CurrentCultureIgnoreCase))
            .OrderByDescending(x => x.Name.StartsWith(term, StringComparison.CurrentCultureIgnoreCase))
            .ThenBy(x => x.Name, StringComparer.CurrentCultureIgnoreCase)
            .Take(limit)
            .ToList();

    /// <inheritdoc />
    IGameEntry IRecommendationHost.Entry(uint appId)
        => Entry(appId);

    /// <inheritdoc />
    void IGameActions.Open(IGameEntry entry)
    {
        details.Cancel();
        details = new();
        IGameDetails? previous = Details;
        Details = new GameDetails(entry, store, images, Tags, videos, country, ExpectPurchase);
        _ = Want([entry.AppId], QueuePriority.Opened);
        if (OpensOnDetails)
        {
            Details.ShowDetailsCommand.Execute(null);
        }

        previous?.Close();
        _ = Details.Load(details.Token);
    }

    /// <inheritdoc />
    void IGameActions.OpenAppraisal(IGameEntry entry)
    {
        DismissAppraisal();
        Appraising = new AppraisalEditor(descriptors, entry, cancellation => LoadBanner(entry.AppId, cancellation), CloseAppraisal);
        _ = Want([entry.AppId], QueuePriority.Opened);
    }

    /// <inheritdoc />
    async Task IGameActions.Steam(IGameEntry entry, SteamAction action)
    {
        try
        {
            switch (action)
            {
                case SteamAction.OpenFolder when entry.Installed is InstalledGame game:
                    await links.OpenFolder(game.Path);
                    break;
                case SteamAction.OpenPrefix when entry.Installed?.PrefixPath is string prefix:
                    await links.OpenFolder(prefix);
                    break;
                case SteamAction.OpenFolder or SteamAction.OpenPrefix:
                    break;
                default:
                    await links.Run(action, entry.AppId);
                    if (action == SteamAction.ShowStore)
                    {
                        ExpectPurchase(entry);
                    }

                    break;
            }
        }
        catch (SteamClientException exception)
        {
            ErrorMessage = exception.Message;
        }
    }

    partial void OnListChanged(GameList value)
    {
        OnStatusChanged();
        OnPropertyChanged(nameof(IsRecommendedList));
        OnPropertyChanged(nameof(IsDetailed));
        OnPropertyChanged(nameof(ChosenFilterCount));
        OnPropertyChanged(nameof(HasChosenFilters));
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

    /// <inheritdoc />
    public void Reactivate()
    {
        if (purchaseExpected is DateTimeOffset since && DateTimeOffset.Now - since > purchaseWindow)
        {
            purchaseExpected = null;
        }

        if (purchaseExpected is not null)
        {
            _ = Look(purchaseRetries);
        }
    }

    private void ExpectPurchase(IGameEntry entry)
    {
        if (!entry.IsOwned)
        {
            purchaseExpected = DateTimeOffset.Now;
        }
    }

    // Steam's list can trail a purchase, so a look that finds nothing new is repeated after each of the delays.
    private async Task Look(IReadOnlyList<TimeSpan> delays)
    {
        if (session is not SteamSession current || isLooking)
        {
            return;
        }

        isLooking = true;
        CancellationToken cancellation = lifetime.Token;
        try
        {
            for (int attempt = 0; attempt <= delays.Count; attempt++)
            {
                if (attempt > 0)
                {
                    await Task.Delay(delays[attempt - 1], cancellation);
                }

                if (!isRefreshing && await Read(current, cancellation))
                {
                    purchaseExpected = null;
                    return;
                }
            }
        }
        catch (OperationCanceledException)
        {
        }
        finally
        {
            isLooking = false;
        }
    }

    // Adds what is newly owned, never removes anything: this read leaves out the shared games, so it is not all of the library.
    private async Task<bool> Read(SteamSession current, CancellationToken cancellation = default)
    {
        try
        {
            IReadOnlyList<OwnedGame> owned = await library.ReadOwned(current, cancellation);
            cancellation.ThrowIfCancellationRequested();
            OwnedGame[] bought = [.. owned.Where(x => !entries.TryGetValue(x.AppId, out IGameEntry? entry) || entry.Owned is null || (entry.Owned.IsShared && !x.IsShared))];
            if (bought.Length == 0)
            {
                return false;
            }

            foreach (OwnedGame game in bought)
            {
                Entry(game.AppId).Owned = game;
            }

            SetEditable();
            Sync();
            await ReadLists([], cancellation);
            await Save(current, cancellation);
            return true;
        }
        catch (SteamLibraryException exception) when (exception.IsSessionRejected)
        {
            SessionRejected?.Invoke(exception.Message);
            throw new OperationCanceledException();
        }
        catch (SteamLibraryException)
        {
            return false;
        }
    }

    private async Task Refresh(CancellationToken cancellation = default)
    {
        if (session is not SteamSession current)
        {
            return;
        }

        // Opening reads from Steam only once a day, where asking for it always does.
        bool isAutomatic = isOpening;
        isOpening = false;
        List<string> problems = [];
        ErrorMessage = null;
        isRefreshing = true;
        described.Clear();
        Page.Refresh();
        Recommendations.Page.Refresh();
        try
        {
            // First, so that a list is already filtered when it first has games.
            await ReadPreferences(current, problems, cancellation);
            await ReadViews(current, problems, cancellation);
            await ReadAppraisals(current, problems, cancellation);
            await ReadTracked(current, problems, cancellation);
            await ReadCache(current, cancellation);
            await ReadDescriptors(current, problems, cancellation);
            if (isAutomatic && IsRefreshedToday)
            {
                await KeepSaved(current, problems, cancellation);
            }
            else
            {
                RefreshStatus = "Refreshing...";
                await ReadSteam(current, problems, cancellation);
                if (problems.Count == 0)
                {
                    refreshed = clock.GetUtcNow();
                }

                await Save(current, cancellation);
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

        // An abandoned refresh can still fail in other ways, and must not touch what has replaced it.
        if (cancellation.IsCancellationRequested)
        {
            return;
        }

        isRefreshing = false;
        RefreshStatus = null;
        Sync();
        _ = Want(entries.Values.Where(x => x.IsOwned || x.IsWishlisted || x.IsTracked || x.Appraisal is not null).Select(x => x.AppId).ToList(), QueuePriority.Library);

        // Neither of these may come after the problems are shown, since starting a search clears what is shown.
        AllowSearching();
        CompleteSearch();
        if (problems.Count > 0)
        {
            ErrorMessage = string.Join(" ", problems.Distinct());
        }
    }

    // What was read earlier today stands. Signing in to the store is still needed to change the wishlist and ignored games,
    // and games saved without even a name are asked about, as lists would otherwise show them as bare numbers.
    private async Task KeepSaved(SteamSession current, List<string> problems, CancellationToken cancellation = default)
    {
        isLibraryRead = true;
        web = await library.SignInToStore(current, cancellation);
        cancellation.ThrowIfCancellationRequested();
        if (web is null)
        {
            problems.Add(noWebSignIn);
        }

        SetEditable();
        described.UnionWith(entries.Values.Where(x => x.Info is not null || x.Owned is not null).Select(x => x.AppId));
        await ReadInfo(problems, cancellation);
    }

    // Read once per account: only this app changes them.
    private async Task ReadDescriptors(SteamSession current, List<string> problems, CancellationToken cancellation = default)
    {
        if (descriptors.IsOpen)
        {
            return;
        }

        try
        {
            await descriptors.Open(current.AccountName, country, cancellation);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or InvalidDataException)
        {
            problems.Add($"Your game descriptions could not be read. {exception.Message}");
        }
    }

    private async Task Want(IReadOnlyList<uint> appIds, QueuePriority priority)
    {
        CancellationToken cancellation = lifetime.Token;
        try
        {
            await descriptors.Want(appIds, priority, cancellation);
        }
        catch (OperationCanceledException) when (cancellation.IsCancellationRequested)
        {
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or InvalidDataException)
        {
            ErrorMessage = $"Games could not be queued for describing. {exception.Message}";
        }
    }

    // What the AI makes its descriptors from.
    private async Task<TreeEvidence> GatherEvidence(CancellationToken cancellation = default)
    {
        IRecommendationHost host = this;
        IReadOnlyList<IGameEntry> appraised = await host.GetAppraised(cancellation);
        return evidenceBuilder.Build(
            appraised,
            host.GetDismissed(),
            host.GetTracked(),
            Tags.Name,
            descriptors.Notes
                .Select(x => (entries.TryGetValue(x.AppId, out IGameEntry? entry) ? entry.Name : $"App {x.AppId}", descriptors.Appraised?.Invoke(x.AppId), x.Liked, x.Disliked))
                .ToList());
    }

    private void OnDescriptorsChanged()
    {
        List<StoreTag> offered = descriptors.Tree.Descriptors.Select(x => new StoreTag { Id = x.Id, Name = x.Name }).ToList();
        Descriptors.SetTags(offered);
        Recommendations.Seeds.SetDescriptors(offered);
        RankDescriptors();
        OnStatusChanged();
    }

    private void OnStatusChanged()
    {
        OnPropertyChanged(nameof(Status));
        OnPropertyChanged(nameof(IsStatusBusy));
        OnPropertyChanged(nameof(StatusTotal));
        OnPropertyChanged(nameof(StatusDone));
    }

    // Whatever lists descriptors by how much they are liked follows the notes and the appraisals of their games.
    private void RankDescriptors()
    {
        IReadOnlyDictionary<int, int> scores = descriptors.Scores;
        DescriptorSections.Rank(scores);
        Recommendations.Seeds.Rank(scores);
        Taste?.Rank();
    }

    private void OnDescribed(IReadOnlyList<uint> appIds)
    {
        RankDescriptors();
        if (Descriptors.ChosenCount == 0)
        {
            return;
        }

        Sync();
        if (Descriptors.Included.Count > 0)
        {
            _ = ListDescribed();
        }
    }

    // A game is only described once it is known of, but need not still be in any list of this machine.
    private async Task ListDescribed()
    {
        uint[] missing = descriptors.Descriptions.Keys
            .Where(x => !entries.TryGetValue(x, out IGameEntry? entry) || (entry.Info is null && entry.Owned is null))
            .ToArray();
        if (missing.Length == 0)
        {
            return;
        }

        CancellationToken cancellation = lifetime.Token;
        try
        {
            IReadOnlyList<StoreGame> games;
            try
            {
                games = await store.GetGames(missing, country, cancellation);
            }
            catch (SteamStoreException)
            {
                // What was read to describe them is good enough to list them by.
                games = await descriptors.Listings(missing, cancellation);
            }

            cancellation.ThrowIfCancellationRequested();
            foreach (StoreGame game in games)
            {
                Entry(game.AppId).Info = game;
            }

            Sync();
        }
        catch (OperationCanceledException) when (cancellation.IsCancellationRequested)
        {
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or InvalidDataException)
        {
            ErrorMessage = exception.Message;
        }
    }

    private IReadOnlyList<int> DescriptorsOf(uint appId)
        => descriptors.Descriptions.TryGetValue(appId, out GameDescription? description) ? descriptors.Tree.Present(description) : [];

    // These screens are reached from the games alone, so that going back from them always returns there.
    private void ShowTaste()
    {
        Show(GameList.All);
        Taste = new DescriptorScreen(descriptors);
        Taste.PropertyChanged += OnTasteChanged;
        OnStatusChanged();
    }

    private void ShowSettings()
    {
        Show(GameList.All);
        IsSettingsShown = true;
    }

    private void CloseTaste()
    {
        IDescriptorScreen? closing = Taste;
        Taste = null;
        if (closing is not null)
        {
            closing.PropertyChanged -= OnTasteChanged;
            closing.Close();
            OnStatusChanged();
        }
    }

    private void OnTasteChanged(object? sender, PropertyChangedEventArgs args)
    {
        if (args.PropertyName == nameof(IDescriptorScreen.IsProposing))
        {
            OnStatusChanged();
        }
    }

    // Read once per account, so that a refresh leaves the filters and the seed as the user has them.
    private async Task ReadViews(SteamSession current, List<string> problems, CancellationToken cancellation = default)
    {
        foreach (INamedSettings settings in (INamedSettings[])[Views, Recommendations.SavedSeeds])
        {
            try
            {
                await settings.Load(current.AccountName, cancellation);
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or InvalidDataException)
            {
                problems.Add($"Your {settings.Noun}s could not be read. {exception.Message}");
            }
        }
    }

    // Read once per account: only this app changes them.
    private async Task ReadPreferences(SteamSession current, List<string> problems, CancellationToken cancellation = default)
    {
        if (arePreferencesLoaded)
        {
            return;
        }

        try
        {
            Preferences saved = await preferenceStore.Load(current.AccountName, cancellation);
            cancellation.ThrowIfCancellationRequested();
            OpensOnDetails = saved.OpensOnDetails;
            arePreferencesLoaded = true;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or InvalidDataException)
        {
            problems.Add($"Your preferences could not be read. {exception.Message}");
        }
    }

    partial void OnOpensOnDetailsChanged(bool value)
    {
        if (arePreferencesLoaded)
        {
            _ = SavePreferences(value);
        }
    }

    private async Task SavePreferences(bool opensOnDetails)
    {
        if (session is not SteamSession current)
        {
            return;
        }

        CancellationToken cancellation = lifetime.Token;
        try
        {
            await preferenceStore.Save(current.AccountName, new() { OpensOnDetails = opensOnDetails }, cancellation);
        }
        catch (OperationCanceledException) when (cancellation.IsCancellationRequested)
        {
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or InvalidDataException)
        {
            ErrorMessage = $"Your preferences could not be saved. {exception.Message}";
        }
    }

    // Read once per account: only this app changes them.
    private async Task ReadTracked(SteamSession current, List<string> problems, CancellationToken cancellation = default)
    {
        if (areTrackedLoaded)
        {
            return;
        }

        try
        {
            IReadOnlyDictionary<uint, Tracking> saved = await trackedStore.Load(current.AccountName, cancellation);
            IReadOnlyDictionary<uint, Dismissal> savedDismissals = await dismissalStore.Load(current.AccountName, cancellation);
            cancellation.ThrowIfCancellationRequested();
            areTrackedLoaded = true;
            dismissed.Clear();
            foreach ((uint appId, Dismissal level) in savedDismissals)
            {
                dismissed[appId] = level;
                Entry(appId).SavedDismissal = level;
            }

            tracked.Clear();
            foreach ((uint appId, Tracking level) in saved)
            {
                tracked[appId] = level;
                Entry(appId).SavedTracking = level;
            }

            foreach (IGameEntry entry in entries.Values)
            {
                entry.CanTrack = true;
            }
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or InvalidDataException)
        {
            problems.Add($"Your tracked games could not be read. {exception.Message}");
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

            RankDescriptors();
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

        refreshed = saved.Refreshed;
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
        await saving.WaitAsync(cancellation);
        try
        {
            // The entries are another account's once this one has been left, and until what is saved has been read they
            // are not all of this one's, so saving them would drop the rest.
            if (session != current || !isCacheRead)
            {
                return;
            }

            LibrarySnapshot snapshot = new()
            {
                Account = current.AccountName,
                Country = country,
                Refreshed = refreshed,
                Games = entries.Values.Select(x => x.Owned).OfType<OwnedGame>().ToList(),
                Lists = areListsLoaded
                    ? new()
                    {
                        Wishlist = entries.Values.Where(x => x.IsWishlisted).Select(x => x.AppId).ToList(),
                        Ignored = entries.Values.Where(x => x.IsIgnored).Select(x => x.AppId).ToList()
                    }
                    : null,
                Info = entries.Values.Where(IsCached).Select(x => x.Info).OfType<StoreGame>().ToList(),
                Tags = storeTags
            };
            await cache.Save(snapshot, cancellation);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or InvalidDataException)
        {
            // Only a copy of what Steam has: losing it costs no more than a slower start. A database that cannot be used
            // is told of when the user's own choices are read from it.
        }
        finally
        {
            saving.Release();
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
            isLibraryRead = true;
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
        await SaveProgress(cancellation);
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
        Recommendations.Seeds.SetTags(tags);
        foreach (IGameEntry entry in entries.Values)
        {
            entry.RefreshTags();
        }
    }

    private async Task ReadLists(List<string> problems, CancellationToken cancellation = default)
    {
        if (web is null)
        {
            problems.Add(noWebSignIn);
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
            .Where(x => IsCached(x) && !described.Contains(x.AppId))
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
                await SaveProgress(cancellation);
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

    // Saved as it is read, so that closing the app partway loses little.
    private Task SaveProgress(CancellationToken cancellation = default)
        => session is SteamSession current ? Save(current, cancellation) : Task.CompletedTask;

    private bool IsCached(IGameEntry entry)
        => entry.IsOwned || entry.IsTracked || entry.IsIgnored || entry.Appraisal is not null;

    private IGameEntry Entry(uint appId)
    {
        if (!entries.TryGetValue(appId, out IGameEntry? entry))
        {
            entry = new GameEntry(appId, this)
            {
                CanEdit = IsEditable,
                CanAppraise = areAppraisalsLoaded,
                CanTrack = areTrackedLoaded,
                SavedTracking = tracked.TryGetValue(appId, out Tracking level) ? level : null,
                SavedDismissal = dismissed.TryGetValue(appId, out Dismissal dismissal) ? dismissal : null,
                CanUseSteam = installation.IsFound,
                Installed = installation.Games.GetValueOrDefault(appId),
                LocalSettings = installation.Settings.GetValueOrDefault(appId),
                Appraisal = appraisals.TryGetValue(appId, out Appraisal appraisal) ? appraisal : null
            };
            entries.Add(appId, entry);
        }

        return entry;
    }

    // Steam changes its files as games are installed and updated, so they are read again for as long as the account is open.
    private async Task Watch(string accountName, CancellationToken cancellation)
    {
        try
        {
            using PeriodicTimer timer = new(installInterval);
            do
            {
                SteamInstallation read = await install.Read(accountName, cancellation);
                if (!read.IsSameAs(installation))
                {
                    installation = read;
                    foreach (IGameEntry entry in entries.Values)
                    {
                        Install(entry);
                    }

                    // Steam only installs what the account has, so a game installed that is not owned was bought elsewhere.
                    if (isLibraryRead && entries.Values.Where(x => x.Installed is not null && !x.IsOwned).ToList().Count(x => unexplained.Add(x.AppId)) > 0)
                    {
                        _ = Look([]);
                    }
                }
            }
            while (await timer.WaitForNextTickAsync(cancellation));
        }
        catch (OperationCanceledException)
        {
        }
    }

    private void Install(IGameEntry entry)
    {
        entry.CanUseSteam = installation.IsFound;
        entry.Installed = installation.Games.GetValueOrDefault(entry.AppId);
        entry.LocalSettings = installation.Settings.GetValueOrDefault(entry.AppId);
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
        Views.Dismiss();
        Recommendations.SavedSeeds.Dismiss();
        DismissAppraisal();
        CloseDetails();
        CloseTaste();
        IsSettingsShown = false;
        if (List == list)
        {
            return;
        }

        StopSearch();
        ErrorMessage = null;
        List = list;
        if (list == GameList.Recommended)
        {
            return;
        }

        if (!IsSearched)
        {
            Rebuild();
        }
        else if (results is not null)
        {
            // Returning to results that still fit the filters, less what is known by now not to.
            kept.Clear();
            ListSearched([]);
            ShowGames(true);
            if (IsShort())
            {
                StartSearch(true, TimeSpan.Zero);
            }
        }
        else
        {
            StartSearch(false, TimeSpan.Zero);
        }
    }

    /// <inheritdoc />
    void IViewHost.FilterBy(FilterSet filters)
    {
        // First, so that games listed anew get cards of the right kind.
        ((IViewHost)this).IsDetailed = filters.IsDetailed;

        // Filtering anew goes back to the top of the list, which is not worth it when nothing would change.
        if (filters.IsChosenIn(this))
        {
            CountFilters();
        }
        else
        {
            filters.ApplyTo(this);
            Apply();
        }
    }

    private void CountFilters()
    {
        OnPropertyChanged(nameof(ChosenFilterCount));
        OnPropertyChanged(nameof(HasChosenFilters));
        Views.Reconsider();
    }

    private void Apply()
    {
        CountFilters();
        if (session is null)
        {
            return;
        }

        if (Descriptors.Included.Count > 0)
        {
            _ = ListDescribed();
        }

        // Results found with other filters or in another order are stale.
        results = null;
        if (IsSearched)
        {
            StartSearch(false, searchDelay);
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

    // For what the user asks to see: from the top, without the games that were kept in the list before.
    private void Rebuild()
    {
        kept.Clear();
        if (IsSearched || List == GameList.Recommended)
        {
            return;
        }

        Games = Arrange([]);
        ShowGames(true);
    }

    // For what arrives by itself, and for the user's own changes to a game: the user stays where they are, the cards are changed
    // in place, and a game whose change moves it in the order moves with it.
    private void Sync()
    {
        if (List == GameList.Recommended)
        {
            return;
        }

        HashSet<IGameEntry> staying = [.. Games.Where(x => kept.Contains(x.AppId))];
        if (!IsSearched)
        {
            Games = Arrange(staying);
            ShowGames(false);
        }
        else if (results is not null || IsLed)
        {
            ListSearched(staying);
            ShowGames(false);
        }
    }

    private List<IGameEntry> Arrange(HashSet<IGameEntry> staying)
    {
        string name = NameFilter.Trim();
        return Sorted(entries.Values.Where(x => staying.Contains(x) || (IsMember(x) && IsPresentable(x) && Passes(x, name))));
    }

    // While refreshing, a game is not listed before there is anything to show of it.
    private bool IsPresentable(IGameEntry entry)
        => !isRefreshing || entry.Info is not null || entry.Owned is not null || described.Contains(entry.AppId);

    // Whether a game of this machine passes the filters.
    private bool Passes(IGameEntry entry, string name)
        => entry.Name.Contains(name, StringComparison.CurrentCultureIgnoreCase) && Ownership.Matches(entry.Ownership) && Tags.Matches(entry.Info?.TagIds ?? [])
            && Descriptors.Matches(DescriptorsOf(entry.AppId))
            && Traits.Matches(entry.Info?.Traits ?? GameTraits.None) && PassesAppraisal(entry) && PassesRanges(entry);

    private List<IGameEntry> Sorted(IEnumerable<IGameEntry> games)
        => Order(games).ThenBy(x => x.Name, StringComparer.CurrentCultureIgnoreCase).ToList();

    private IOrderedEnumerable<IGameEntry> Order(IEnumerable<IGameEntry> games)
        => Sort.Value switch
        {
            GameSort.Appraisal => games.OrderByDescending(x => x.Appraisal is Appraisal appraisal ? (int)appraisal : 0),
            GameSort.Tracking => games.OrderByDescending(x => x.Tracking is Tracking level ? (int)level : 0),
            GameSort.Rating => ByRating(games),
            GameSort.Price => games.OrderBy(PriceOf),
            GameSort.Discount => games.OrderByDescending(DiscountOf),
            GameSort.LastPlayed => ByLastPlayed(games),
            GameSort.Playtime => games.OrderByDescending(x => x.Owned?.Playtime ?? TimeSpan.Zero),
            GameSort.Size => games.OrderByDescending(x => x.Installed?.SizeOnDisk ?? 0),
            GameSort.ReleaseDate => Release.Value.Period == ReleasePeriod.Upcoming
                ? games.OrderBy(x => x.Info?.ReleaseDate ?? DateTimeOffset.MaxValue)
                : games.OrderByDescending(x => x.Info?.ReleaseDate ?? DateTimeOffset.MinValue),
            GameSort.Alphabetical => games.OrderBy(x => x.Name, StringComparer.CurrentCultureIgnoreCase),
            GameSort.Random => games.OrderBy(x => Shuffled(x.AppId)),
            _ => IsByLastPlayed ? ByLastPlayed(games) : ByRating(games)
        };

    // The same for a game for as long as the random order is the one chosen, so that games do not move when something changes.
    private int Shuffled(uint appId)
        => HashCode.Combine(appId, Sort.Seed);

    private IOrderedEnumerable<IGameEntry> ByRating(IEnumerable<IGameEntry> games)
        => games.OrderByDescending(x => x.Info?.RatingScore ?? -1);

    private IOrderedEnumerable<IGameEntry> ByLastPlayed(IEnumerable<IGameEntry> games)
        => games.OrderByDescending(x => x.Owned?.LastPlayed ?? DateTimeOffset.MinValue);

    // What a list kept here is drawn from, before the rest of the filters.
    private bool IsMember(IGameEntry entry)
        => Ownership.Included != GameOwnership.None ? Ownership.Matches(entry.Ownership)
            : Descriptors.Included.Count > 0 ? descriptors.Descriptions.ContainsKey(entry.AppId)
            : entry.Appraisal is not null;

    private bool PassesAppraisal(IGameEntry entry)
        => Appraisals.Value.Contains(entry.Appraisal);

    private bool PassesRanges(IGameEntry entry)
        => Rating.Value.Contains(entry.Info?.ReviewPercent) && ReviewCount.Value.Contains(entry.Info?.ReviewCount) && Release.Value.Contains(entry.Info, Today)
            && Price.Value.Contains(entry.Info?.Price) && Discount.Value.Contains(entry.Info is null ? null : DiscountOf(entry));

    // What the card shows: a game that is owned is not on sale to its owner.
    private int DiscountOf(IGameEntry entry)
        => entry.IsDiscounted ? entry.Info!.DiscountPercent : 0;

    // What the card shows: a game that is owned has no price to its owner.
    private decimal PriceOf(IGameEntry entry)
        => entry.IsOwned ? decimal.MaxValue : entry.Info?.Price ?? decimal.MaxValue;

    // Which games lead the search results. A game kept in the list stays on the side of the store's matches it was on, unless
    // a change of the user's has made the order lead with it.
    private List<IGameEntry> Lead(HashSet<IGameEntry> staying)
    {
        if (!IsLed)
        {
            return [];
        }

        string name = NameFilter.Trim();
        return Sorted(entries.Values.Where(x => staying.Contains(x) ? leading.Contains(x) || Leads(x) : Leads(x) && IsPresentable(x) && Passes(x, name)));
    }

    // Whether the order says something about a game that only this machine knows.
    private bool Leads(IGameEntry entry)
        => Sort.Value switch
        {
            GameSort.Appraisal => entry.Appraisal is not null,
            GameSort.Tracking => entry.IsTracked,
            GameSort.Playtime => entry.Owned?.Playtime > TimeSpan.Zero,
            GameSort.Size => entry.Installed is not null,
            GameSort.Discount => entry.IsDiscounted,
            _ => entry.Owned?.LastPlayed is not null
        };

    // The games leading the search results, then what of the store's matches is shown and is not among them. Decided here
    // and now, since what belongs to the account can arrive after them.
    private List<IGameEntry> Showable(List<IGameEntry> head, HashSet<IGameEntry> staying)
    {
        HashSet<IGameEntry> listed = [.. head];
        return
        [
            .. head,
            .. (results ?? []).Where(x => !listed.Contains(x) && ((Ownership.Matches(x.Ownership) && Descriptors.Matches(DescriptorsOf(x.AppId))) || staying.Contains(x)))
        ];
    }

    private void ListSearched(HashSet<IGameEntry> staying)
    {
        List<IGameEntry> head = Lead(staying);
        leading = [.. head];
        Games = Showable(head, staying);
    }

    // Shows as many of the games as the loaded rows hold, from the first rows again for another list.
    private void ShowGames(bool isReplaced)
    {
        if (isReplaced)
        {
            Page.Rows.Restart();
        }

        // Headed by what the games are sorted by, so that the levels of an appraisal or of tracking do not run together.
        Page.SectionOf = Sort.Value switch
        {
            GameSort.Appraisal => x => new() { Name = x.Appraisal?.ToString() ?? "Unappraised", Appraisal = x.Appraisal },
            GameSort.Tracking => x => new() { Name = x.Tracking?.ToString() ?? "Untracked", Tracking = x.Tracking },
            _ => null
        };
        Page.Show(Games.Take(Page.Rows.Count).Select(x => (x, string.Empty)).ToList(), country, isReplaced);
        _ = Want(Games.Take(Page.Rows.Count).Select(x => x.AppId).ToList(), QueuePriority.Seen);
    }

    // The end of the loaded rows is in sight. Further rows are loaded only once these are full and there is more to fill
    // them with, so that being told again and again while the store is read adds nothing.
    private void More()
    {
        if (List == GameList.Recommended)
        {
            return;
        }

        // A reading that failed or gave up waits for the user to ask for it again.
        bool isUnread = IsSearched && results is not null && nextStart < allTotal && !CanRetry && Searching.IsCompleted;
        if (Games.Count > Page.Rows.Count || (isUnread && Games.Count == Page.Rows.Count))
        {
            Page.Rows.Extend();
        }
        else if (!isUnread)
        {
            return;
        }

        Fill();
    }

    private void Fill()
    {
        ShowGames(false);
        if (IsSearched && results is not null && Searching.IsCompleted && !CanRetry && IsShort())
        {
            StartSearch(true, TimeSpan.Zero);
        }
    }

    // Whether the store has to be read further before the loaded rows of its games can be filled.
    private bool IsShort()
        => nextStart < allTotal && Showable(Lead([]), []).Count < Page.Rows.Count;

    private void Retry()
    {
        if (CanRetry)
        {
            StartSearch(results is not null, TimeSpan.Zero);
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

        CanRetry = false;
    }

    private void StartSearch(bool isFurther, TimeSpan delay, bool keepsPlace = false)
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
            ListSearched([]);
            ShowGames(!keepsPlace);
        }

        // The store is viewed from the account's country, so until that is known the search waits.
        if (!isCountryKnown)
        {
            return;
        }

        Searching = Search(delay, search.Token);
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
            StartAwaitedSearch();
        }
    }

    // For a first search that the user did not just ask for, which leaves them where they are.
    private void StartAwaitedSearch()
        => StartSearch(false, TimeSpan.Zero, true);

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
            StartAwaitedSearch();
        }
        else if (!CanRetry && IsShort())
        {
            StartSearch(true, TimeSpan.Zero);
        }
    }

    private async Task Search(TimeSpan delay, CancellationToken cancellation = default)
    {
        SearchStatus = "Searching the store...";
        int requests = 0;
        try
        {
            await Task.Delay(delay, cancellation);
            await StartAtRandom(cancellation);
            await StartAtLowestPrice(cancellation);

            // Some games are left out here, so filling the rows can take more than one request.
            do
            {
                StoreSearchQuery query = Query();
                StoreSearchPage found = await store.Search(query, cancellation);
                Dictionary<uint, StoreGame> info = (await store.GetGames(found.AppIds, country, cancellation)).ToDictionary(x => x.AppId);
                cancellation.ThrowIfCancellationRequested();
                results ??= [];
                IEnumerable<uint> ordered = Sort.Value == GameSort.Random ? found.AppIds.OrderBy(Shuffled) : found.AppIds;
                foreach (uint appId in ordered)
                {
                    IGameEntry entry = Entry(appId);
                    entry.Info = info.GetValueOrDefault(appId) ?? entry.Info;

                    // The store lists first, alphabetically, games that it gives no name, which have no place in such a list.
                    bool isNameless = query.Order == StoreSearchOrder.Name && !info.ContainsKey(appId);

                    // The store can repeat a game on a later request when ratings move in between.
                    if (!isNameless && !results.Contains(entry) && Descriptors.Matches(DescriptorsOf(appId)) && !Traits.Excludes(entry.Info?.Traits ?? GameTraits.None) && PassesRanges(entry))
                    {
                        results.Add(entry);
                    }
                }

                allTotal = found.Total;
                nextStart = found.AppIds.Count > 0 && !IsPastWindow(query, found.AppIds, info) && !IsPastPrice(query, found.AppIds, info) ? nextStart + query.Count : allTotal;
            }
            while (IsShort() && ++requests < searchLimit);

            if (IsShort())
            {
                OfferRetry(string.Create(CultureInfo.InvariantCulture, $"Search Further ({nextStart:N0} of {allTotal:N0} searched)"));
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
            OfferRetry("Try Again");
        }

        SearchStatus = null;
        if (results is not null)
        {
            ListSearched([.. Games.Where(x => kept.Contains(x.AppId))]);
            ShowGames(false);
        }
    }

    // The unreleased are never asked for by rating, as the store then leaves out all those without reviews.
    private StoreSearchOrder SearchOrder()
        => Sort.Value switch
        {
            GameSort.Alphabetical => StoreSearchOrder.Name,
            GameSort.Price => StoreSearchOrder.Price,
            _ when Release.Value.Period == ReleasePeriod.Upcoming => StoreSearchOrder.Upcoming,
            GameSort.Rating => StoreSearchOrder.Rating,
            GameSort.ReleaseDate => StoreSearchOrder.Newest,
            _ => Release.Value.SearchOrder(Today)
        };

    private StoreSearchQuery Query()
        => new()
        {
            Term = NameFilter.Trim(),
            IncludedTags = Tags.Included,
            ExcludedTags = Tags.Excluded,
            RequiredTraits = Traits.Included,
            MaximumPrice = Price.Value.Maximum,
            Order = SearchOrder(),
            IsUpcomingOnly = Release.Value.Period == ReleasePeriod.Upcoming,
            Start = nextStart,
            Count = IsSiftedHere ? searchSizeSifted : searchSize,
            Country = country
        };

    // The store cannot order by chance, so a random order starts from a page of its matches chosen by chance, which needs their number. Newest
    // first is left alone, as a page past the release window would end the search.
    private async Task StartAtRandom(CancellationToken cancellation)
    {
        StoreSearchQuery query = Query();
        if (Sort.Value != GameSort.Random || nextStart != 0 || results is not null || query.Order == StoreSearchOrder.Newest)
        {
            return;
        }

        StoreSearchPage probe = await store.Search(query with { Count = 1 }, cancellation);
        allTotal = probe.Total;
        nextStart = Random.Shared.Next((allTotal + query.Count - 1) / query.Count) * query.Count;
    }

    // The store cannot be asked for a lowest price, and can have most of its games under one. Listed cheapest first, where
    // those from it up begin is found by halving.
    private async Task StartAtLowestPrice(CancellationToken cancellation = default)
    {
        StoreSearchQuery query = Query();
        if (query.Order != StoreSearchOrder.Price || nextStart != 0 || results is not null || Price.Value.Minimum is not decimal lowest)
        {
            return;
        }

        int below = 0;
        int above = (await store.Search(query with { Count = 1 }, cancellation)).Total;
        while (above - below > query.Count)
        {
            int middle = below + ((above - below) / 2);
            StoreSearchPage probe = await store.Search(query with { Start = middle, Count = 1 }, cancellation);
            List<decimal> prices = (await store.GetGames(probe.AppIds, country, cancellation)).Select(x => x.Price).OfType<decimal>().Order().ToList();

            // By the middle price of those sent, as the store files a few games away from their price.
            if (prices.Count > 0 && prices[prices.Count / 2] < lowest)
            {
                below = middle;
            }
            else
            {
                above = middle;
            }
        }

        nextStart = below;
    }

    // Cheapest first, a page of games all over the highest price leaves nothing further on that could be under it. The store
    // is asked for a highest price only in the US, so elsewhere it goes on to the dearer games.
    private bool IsPastPrice(StoreSearchQuery query, IReadOnlyList<uint> appIds, Dictionary<uint, StoreGame> info)
    {
        if (query.Order != StoreSearchOrder.Price || Price.Value.Maximum is not decimal highest)
        {
            return false;
        }

        List<decimal> prices = appIds.Select(x => info.GetValueOrDefault(x)?.Price).OfType<decimal>().ToList();
        return prices.Count > 0 && prices.All(x => x > highest);
    }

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

    private void OfferRetry(string text)
    {
        RetryText = text;
        CanRetry = true;
    }

    // A save can end after another game's box has taken the place of the one that asked.
    private void CloseAppraisal(IAppraisalEditor closing)
    {
        if (Appraising == closing)
        {
            DismissAppraisal();
        }
    }

    private void DismissAppraisal()
    {
        IAppraisalEditor? closing = Appraising;
        Appraising = null;
        closing?.Close();
    }

    // The banner the game's card shows, asking the store only where no card of it has been kept.
    private async Task<Bitmap?> LoadBanner(uint appId, CancellationToken cancellation = default)
    {
        try
        {
            IReadOnlyDictionary<uint, StoreGameDetails> kept = await cardCache.Load([appId], cancellation);
            StoreGameDetails? found = kept.GetValueOrDefault(appId) ?? await store.GetDetails(appId, country, cancellation);
            return (found?.HeaderLargeUrl ?? found?.HeaderUrl ?? found?.BannerUrl) is string url ? await cardImages.Load(url, cancellation) : null;
        }
        catch (SteamStoreException)
        {
            return null;
        }
    }

    private void CloseDetails()
    {
        details.Cancel();
        IGameDetails? closing = Details;
        Details = null;
        closing?.Close();
    }
}
