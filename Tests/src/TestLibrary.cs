namespace Markwardt.SteamCurator.Tests;

/// <summary>Builds a library view model over mocked Steam services.</summary>
internal sealed class TestLibrary
{
    private readonly Dictionary<uint, StoreGame> catalog = [];

    /// <summary>Initializes a new instance of the <see cref="TestLibrary"/> class.</summary>
    public TestLibrary()
    {
        Store.Setup(x => x.GetTags(It.IsAny<CancellationToken>()))
            .ReturnsAsync([new StoreTag { Id = 1, Name = "Action" }, new StoreTag { Id = 2, Name = "Puzzle" }, new StoreTag { Id = 3, Name = "Horror" }]);
        Store.Setup(x => x.GetGames(It.IsAny<IReadOnlyCollection<uint>>(), It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((IReadOnlyCollection<uint> ids, string _, CancellationToken _) => ids.Where(catalog.ContainsKey).Select(id => catalog[id]).ToList());
        Account.Setup(x => x.GetLists(It.IsAny<WebSignIn>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(() => new AccountLists { Wishlist = Wishlist, Ignored = Ignored });
        Store.Setup(x => x.GetSimilar(It.IsAny<uint>(), It.IsAny<IReadOnlyCollection<int>>(), It.IsAny<IReadOnlyCollection<int>>(), It.IsAny<int>(), It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((uint appId, IReadOnlyCollection<int> _, IReadOnlyCollection<int> _, int _, string _, CancellationToken _) =>
                (Similar.GetValueOrDefault(appId) ?? []).Select(id => catalog[id]).ToList());
        Store.Setup(x => x.GetCards(It.IsAny<IReadOnlyCollection<uint>>(), It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((IReadOnlyCollection<uint> ids, string _, CancellationToken _) => ids.Where(catalog.ContainsKey)
                .Select(id => new StoreGameDetails { Game = catalog[id], ShortDescription = $"About {catalog[id].Name}", HeaderUrl = "header", ScreenshotUrls = ["a", "b", "c", "d"] })
                .ToList());
        Store.Setup(x => x.GetReviews(It.IsAny<StoreReviewQuery>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new StoreReviewPage { Reviews = [] });
        AppraisalStore.Setup(x => x.Load("user", It.IsAny<CancellationToken>()))
            .ReturnsAsync(() => new Dictionary<uint, Appraisal>(Appraisals));
        ViewStore.Setup(x => x.Load("user", It.IsAny<CancellationToken>()))
            .ReturnsAsync(() => Views);

        CustomTagStore.Setup(x => x.Load("user", It.IsAny<CancellationToken>()))
            .ReturnsAsync(() => CustomTags);
        CustomTagStore.Setup(x => x.Save("user", It.IsAny<CustomTagSet>(), It.IsAny<CancellationToken>()))
            .Returns((string _, CustomTagSet tags, CancellationToken _) =>
            {
                CustomTags = tags;
                return Task.CompletedTask;
            });

        TrackedStore.Setup(x => x.Load("user", It.IsAny<CancellationToken>()))
            .ReturnsAsync(() => new Dictionary<uint, Tracking>(Tracked));
        TrackedStore.Setup(x => x.Set("user", It.IsAny<uint>(), It.IsAny<Tracking?>(), It.IsAny<CancellationToken>()))
            .Returns((string _, uint appId, Tracking? tracking, CancellationToken _) =>
            {
                if (tracking is Tracking level)
                {
                    Tracked[appId] = level;
                }
                else
                {
                    Tracked.Remove(appId);
                }

                return Task.CompletedTask;
            });

        SimilarCache.Setup(x => x.Load(It.IsAny<uint>(), It.IsAny<string>(), It.IsAny<int>(), It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((IReadOnlyList<StoreGame>?)null);
        SimilarCache.Setup(x => x.Count(It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new SimilarFrequencies { Lists = 0, Games = new Dictionary<uint, int>() });

        Install.Setup(x => x.Read(It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(() => Steam);
        Links.Setup(x => x.Run(It.IsAny<SteamAction>(), It.IsAny<uint>())).Returns(Task.CompletedTask);
        Links.Setup(x => x.OpenFolder(It.IsAny<string>())).Returns(Task.CompletedTask);
        PreferenceStore.Setup(x => x.Load("user", It.IsAny<CancellationToken>()))
            .ReturnsAsync(() => Preferences);
        PreferenceStore.Setup(x => x.Save("user", It.IsAny<Preferences>(), It.IsAny<CancellationToken>()))
            .Returns((string _, Preferences preferences, CancellationToken _) =>
            {
                Preferences = preferences;
                return Task.CompletedTask;
            });
        DismissalStore.Setup(x => x.Load("user", It.IsAny<CancellationToken>()))
            .ReturnsAsync(() => Dismissed.ToDictionary(x => x, _ => Dismissal.Dismissed).Concat(Expelled.ToDictionary(x => x, _ => Dismissal.Expelled)).ToDictionary());
        DismissalStore.Setup(x => x.Set("user", It.IsAny<uint>(), It.IsAny<Dismissal?>(), It.IsAny<CancellationToken>()))
            .Returns((string _, uint appId, Dismissal? dismissal, CancellationToken _) =>
            {
                Dismissed.Remove(appId);
                Expelled.Remove(appId);
                if (dismissal == Dismissal.Dismissed)
                {
                    Dismissed.Add(appId);
                }
                else if (dismissal == Dismissal.Expelled)
                {
                    Expelled.Add(appId);
                }

                return Task.CompletedTask;
            });

        CardCache.Setup(x => x.Load(It.IsAny<IReadOnlyCollection<uint>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new Dictionary<uint, StoreGameDetails>());

        // Down the middle, so that games are drawn from in their order and no score is moved.
        Chance.Setup(x => x.NextDouble()).Returns(0.5);

        DescriptorStore.Setup(x => x.Load("user", It.IsAny<CancellationToken>()))
            .ReturnsAsync(() => Described);
        DescriptorStore.Setup(x => x.LoadDossiers("user", It.IsAny<IReadOnlyList<uint>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((string _, IReadOnlyList<uint> ids, CancellationToken _) => ids.Where(catalog.ContainsKey).ToDictionary(x => x, x => new GameDossier { Game = catalog[x] }));
        Dossiers.Setup(x => x.Read("user", It.IsAny<IReadOnlyList<uint>>(), It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((string _, IReadOnlyList<uint> ids, string _, CancellationToken _) => ids.Where(catalog.ContainsKey).ToDictionary(x => x, x => new GameDossier { Game = catalog[x] }));
        Describer.Setup(x => x.Describe(It.IsAny<PromptProvider>(), It.IsAny<IReadOnlyList<Descriptor>>(), It.IsAny<IReadOnlyList<GameDossier>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync([]);

        // The games are searched for in the store unless a filter says otherwise.
        Found(0);
    }

    /// <summary>Gets the mocked sign in.</summary>
    public Mock<ISteamLibrary> Library { get; } = new();

    /// <summary>Gets the mocked file of game descriptions.</summary>
    public Mock<IDescriptorStore> DescriptorStore { get; } = new();

    /// <summary>Gets or sets what the file of game descriptions holds, which by default is nothing, with describing not allowed.</summary>
    public DescriptorState Described { get; set; } = new();

    /// <summary>Gets the mocked reading of what games are described from.</summary>
    public Mock<IDossierReader> Dossiers { get; } = new();

    /// <summary>Gets the mocked AI.</summary>
    public Mock<IDescriberAi> Describer { get; } = new();

    /// <summary>Gets the descriptors of the view model last created.</summary>
    public IDescriptorService Descriptors { get; private set; } = null!;

    /// <summary>Gets the mocked randomness of recommendations.</summary>
    public Mock<Random> Chance { get; } = new();

    /// <summary>Gets the mocked catalog.</summary>
    public Mock<ISteamStore> Store { get; } = new();

    /// <summary>Gets the mocked account.</summary>
    public Mock<ISteamAccount> Account { get; } = new();

    /// <summary>Gets the mocked picture downloads.</summary>
    public Mock<IImageLoader> Images { get; } = new();

    /// <summary>Gets the wishlist the account reports.</summary>
    public List<uint> Wishlist { get; } = [];

    /// <summary>Gets the ignored games the account reports.</summary>
    public List<uint> Ignored { get; } = [];

    /// <summary>Gets the mocked appraisal file.</summary>
    public Mock<IAppraisalStore> AppraisalStore { get; } = new();

    /// <summary>Gets the mocked lists kept between runs, which hold nothing unless set up.</summary>
    public Mock<ILibraryCache> Cache { get; } = new();

    /// <summary>Gets the mocked databases.</summary>
    public Mock<IAccountDatabases> Databases { get; } = new();

    /// <summary>Gets the mocked cards kept between runs, which hold nothing unless set up.</summary>
    public Mock<ICardCache> CardCache { get; } = new();

    /// <summary>Gets the mocked video playing.</summary>
    public Mock<IVideoPlayer> Videos { get; } = new();

    /// <summary>Gets the mocked views file.</summary>
    public Mock<IViewStore> ViewStore { get; } = new();

    /// <summary>Gets the mocked custom tags file.</summary>
    public Mock<ICustomTagStore> CustomTagStore { get; } = new();

    /// <summary>Gets the mocked tracked games file.</summary>
    public Mock<ITrackedStore> TrackedStore { get; } = new();

    /// <summary>Gets the mocked cache of similar games, which keeps nothing.</summary>
    public Mock<ISimilarCache> SimilarCache { get; } = new();

    /// <summary>Gets the mocked dismissed games file.</summary>
    public Mock<IDismissalStore> DismissalStore { get; } = new();

    /// <summary>Gets the preference store, which keeps what it is given.</summary>
    public Mock<IPreferenceStore> PreferenceStore { get; } = new();

    /// <summary>Gets the preferences the store holds.</summary>
    public Preferences Preferences { get; set; } = new();

    /// <summary>Gets what reading Steam's files on this computer answers.</summary>
    public Mock<ISteamInstall> Install { get; } = new();

    /// <summary>Gets the Steam client on this computer.</summary>
    public Mock<ISteamLinks> Links { get; } = new();

    /// <summary>Gets or sets what Steam's files on this computer say. By default Steam is not found.</summary>
    public SteamInstallation Steam { get; set; } = new();

    /// <summary>Gets the games saved as dismissed.</summary>
    public HashSet<uint> Dismissed { get; } = [];

    /// <summary>Gets the games the dismissed games file holds as expelled.</summary>
    public HashSet<uint> Expelled { get; } = [];

    /// <summary>Gets how the games saved as tracked are tracked, by application id.</summary>
    public Dictionary<uint, Tracking> Tracked { get; } = [];

    /// <summary>Gets or sets the saved custom tags.</summary>
    public CustomTagSet CustomTags { get; set; } = new();

    /// <summary>Gets or sets the saved views.</summary>
    public SavedViews Views { get; set; } = new();

    /// <summary>Gets or sets what the saved Default view filters by.</summary>
    public FilterSet Defaults
    {
        get => Views.Default;
        set => Views = Views with { Default = value };
    }

    /// <summary>Gets the saved appraisals.</summary>
    public Dictionary<uint, Appraisal> Appraisals { get; } = [];

    /// <summary>Gets what the store considers similar to each game, closest first.</summary>
    public Dictionary<uint, uint[]> Similar { get; } = [];

    /// <summary>Gets the saved session.</summary>
    public SteamSession Session { get; } = new() { AccountName = "user", RefreshToken = "token" };

    /// <summary>Gets the web sign in.</summary>
    public WebSignIn Web { get; } = new() { SteamId = 7, AccessToken = "access" };

    /// <summary>Creates the view model under test.</summary>
    /// <param name="installInterval">How often Steam's files are read again, which is hardly ever by default.</param>
    /// <returns>The view model, which searches without delay and looks for a purchase again at once, twice.</returns>
    public LibraryViewModel Create(TimeSpan? installInterval = null)
        => new(Library.Object, Store.Object, Account.Object, Images.Object, AppraisalStore.Object, new Recommender(Store.Object, SimilarCache.Object, Chance.Object), Cache.Object, Videos.Object, ViewStore.Object, CustomTagStore.Object, TrackedStore.Object, DismissalStore.Object, PreferenceStore.Object, Install.Object, Links.Object, Databases.Object, CardCache.Object, Images.Object, Descriptors = new DescriptorService(DescriptorStore.Object, Dossiers.Object, Describer.Object, TimeProvider.System), TimeSpan.Zero, installInterval ?? TimeSpan.FromHours(1), [TimeSpan.Zero, TimeSpan.Zero]);

    /// <summary>Saves a custom tag as given to some games.</summary>
    /// <param name="id">The tag's number.</param>
    /// <param name="name">Its name.</param>
    /// <param name="appIds">The games that have it.</param>
    public void Tag(int id, string name, params uint[] appIds)
    {
        Dictionary<uint, IReadOnlyList<int>> games = new(CustomTags.Games);
        foreach (uint appId in appIds)
        {
            games[appId] = [.. games.GetValueOrDefault(appId) ?? [], id];
        }

        CustomTags = new() { Tags = [.. CustomTags.Tags, new() { Id = id, Name = name }], Games = games, NextId = Math.Max(CustomTags.NextId, id + 1) };
    }

    /// <summary>Puts a game in the store's catalog.</summary>
    /// <param name="appId">The game.</param>
    /// <param name="name">Its name.</param>
    /// <param name="percent">Its share of positive reviews.</param>
    /// <param name="reviews">Its number of reviews.</param>
    /// <param name="tags">Its tags.</param>
    public void Add(uint appId, string name, int percent = 80, int reviews = 100, params int[] tags)
        => catalog[appId] = new() { AppId = appId, Name = name, ReviewPercent = percent, ReviewCount = reviews, TagIds = tags };

    /// <summary>Sets how a game in the catalog is played and whom it is for.</summary>
    /// <param name="appId">The game.</param>
    /// <param name="traits">Its traits.</param>
    public void Trait(uint appId, GameTraits traits)
        => catalog[appId] = catalog[appId] with { Traits = traits };

    /// <summary>Sets what a game in the catalog costs and when it was or is to be released.</summary>
    /// <param name="appId">The game.</param>
    /// <param name="price">Its price.</param>
    /// <param name="daysAgo">How many days before today it was released, or null for no date.</param>
    /// <param name="isComingSoon">Whether it is yet to be released.</param>
    public void Sell(uint appId, decimal? price, int? daysAgo = null, bool isComingSoon = false)
        => catalog[appId] = catalog[appId] with
        {
            Price = price,
            ReleaseDate = daysAgo is int days ? DateTimeOffset.Now.AddDays(-days) : null,
            IsComingSoon = isComingSoon
        };

    /// <summary>Puts a game in the catalog on sale.</summary>
    /// <param name="appId">The game.</param>
    /// <param name="percent">How much is taken off its price.</param>
    public void Discount(uint appId, int percent)
        => catalog[appId] = catalog[appId] with { PriceText = "$5.00", OriginalPriceText = "$10.00", DiscountPercent = percent };

    /// <summary>Builds what reading from Steam returns.</summary>
    /// <param name="games">The owned games.</param>
    /// <returns>The result.</returns>
    public SteamSignIn SignIn(params OwnedGame[] games)
        => new() { Games = games, Web = Web, Country = "CA" };

    /// <summary>Sets what reading from Steam returns, without any early result.</summary>
    /// <param name="signIn">The result.</param>
    public void Resumes(SteamSignIn signIn)
        => Library.Setup(x => x.Resume(Session, It.IsAny<IProgress<string>>(), It.IsAny<Action<SteamSignIn>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(signIn);

    /// <summary>Makes reading from Steam hand over an early result and then wait to be completed.</summary>
    /// <param name="early">The early result, or null for none.</param>
    /// <returns>Completes the reading.</returns>
    public TaskCompletionSource<SteamSignIn> ResumesSlowly(SteamSignIn? early = null)
    {
        TaskCompletionSource<SteamSignIn> result = new();
        Library.Setup(x => x.Resume(Session, It.IsAny<IProgress<string>>(), It.IsAny<Action<SteamSignIn>>(), It.IsAny<CancellationToken>()))
            .Returns((SteamSession _, IProgress<string>? _, Action<SteamSignIn>? report, CancellationToken cancellation) =>
            {
                if (early is not null)
                {
                    report?.Invoke(early);
                }

                return result.Task.WaitAsync(cancellation);
            });
        return result;
    }

    /// <summary>Sets what the store search finds.</summary>
    /// <param name="total">The number of matches.</param>
    /// <param name="appIds">The games on the page.</param>
    public void Found(int total, params uint[] appIds)
        => Store.Setup(x => x.Search(It.IsAny<StoreSearchQuery>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new StoreSearchPage { AppIds = appIds, Total = total });
}
