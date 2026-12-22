namespace Markwardt.SteamCurator;

/// <summary>The state of one game's information screen.</summary>
internal interface IGameDetails : INotifyPropertyChanged
{
    /// <summary>Gets the game.</summary>
    IGameEntry Entry { get; }

    /// <summary>Gets whether the information is still being read.</summary>
    bool IsLoading { get; }

    /// <summary>Gets why the information could not be shown.</summary>
    string? ErrorMessage { get; }

    /// <summary>Gets the store's information, once read.</summary>
    StoreGameDetails? Details { get; }

    /// <summary>Gets the banner graphic, once downloaded.</summary>
    Bitmap? Banner { get; }

    /// <summary>Gets the title lettering to lay over the banner, once downloaded, or null where the banner carries the title itself.</summary>
    Bitmap? Logo { get; }

    /// <summary>Gets the screenshots and videos, or null while there are none to show.</summary>
    IMediaGallery? Gallery { get; }

    /// <summary>Gets the formatted full description, or null while there is none to show.</summary>
    IDescription? About { get; }

    /// <summary>Gets whether the tab of the description and reviews is shown rather than the overview.</summary>
    bool IsDetailsShown { get; }

    /// <summary>Gets whether the overview of videos, screenshots and facts is shown.</summary>
    bool IsOverviewShown { get; }

    /// <summary>Gets the users' reviews.</summary>
    IGameReviews Reviews { get; }

    /// <summary>Gets the tag names.</summary>
    IReadOnlyList<string> Tags { get; }

    /// <summary>Gets the rating in words and numbers.</summary>
    string RatingText { get; }

    /// <summary>Gets the release date.</summary>
    string ReleaseText { get; }

    /// <summary>Gets the developers.</summary>
    string DeveloperText { get; }

    /// <summary>Gets the publishers.</summary>
    string PublisherText { get; }

    /// <summary>Gets the price, with any discount taken off.</summary>
    string PriceText { get; }

    /// <summary>Gets whether the price is discounted.</summary>
    bool IsDiscounted { get; }

    /// <summary>Gets the size of the discount, such as <c>-25%</c>, or nothing without one.</summary>
    string DiscountText { get; }

    /// <summary>Gets the price before the discount, or nothing without one.</summary>
    string OriginalPriceText { get; }

    /// <summary>Gets when the discount ends, in words, or nothing if there is no discount or the store does not say.</summary>
    string DiscountEndText { get; }

    /// <summary>Gets the systems the game runs on, or nothing if not known.</summary>
    string PlatformsText { get; }

    /// <summary>Gets how well the game runs on a Steam Deck, or nothing if Valve has not said.</summary>
    string DeckText { get; }

    /// <summary>Gets the ways the game is played, or nothing if not known.</summary>
    string PlayersText { get; }

    /// <summary>Gets what else the game offers, or nothing if not known.</summary>
    string FeaturesText { get; }

    /// <summary>Gets the languages of the text in the game, or nothing if not known.</summary>
    string InterfaceLanguagesText { get; }

    /// <summary>Gets the languages the game is spoken in, or nothing if it is not.</summary>
    string AudioLanguagesText { get; }

    /// <summary>Gets the languages of the subtitles where they are not those of the text, or nothing.</summary>
    string SubtitleLanguagesText { get; }

    /// <summary>Gets the address of the game's store page.</summary>
    Uri StoreUrl { get; }

    /// <summary>Tells that the user has gone to the game's store page, so that a purchase there is looked for when they return.</summary>
    void StoreOpened();

    /// <summary>Gets the command that shows the overview.</summary>
    IRelayCommand ShowOverviewCommand { get; }

    /// <summary>Gets the command that shows the description and the reviews.</summary>
    IRelayCommand ShowDetailsCommand { get; }

    /// <summary>Reads the information and then the pictures, and beside them the reviews.</summary>
    /// <param name="cancellation">Abandons the reading.</param>
    /// <returns>A task that completes when everything available is shown.</returns>
    Task Load(CancellationToken cancellation = default);

    /// <summary>Stops any playing video and frees the pictures, once the screen is left.</summary>
    void Close();
}

/// <inheritdoc cref="IGameDetails" />
/// <param name="entry">The game.</param>
/// <param name="store">Reads the information.</param>
/// <param name="images">Downloads the pictures.</param>
/// <param name="tags">Names the tags.</param>
/// <param name="videos">Plays the videos.</param>
/// <param name="country">The country the store is viewed from.</param>
/// <param name="storeOpened">Told when the user has gone to the game's store page, where it can be bought.</param>
internal sealed partial class GameDetails(IGameEntry entry, ISteamStore store, IImageLoader images, ITagFilter tags, IVideoPlayer videos, string country, Action<IGameEntry>? storeOpened = null) : ObservableObject, IGameDetails
{
    private IRelayCommand? showOverview;
    private IRelayCommand? showDetails;

    /// <inheritdoc />
    public IGameEntry Entry => entry;

    /// <inheritdoc />
    public IRelayCommand ShowOverviewCommand => showOverview ??= new RelayCommand(() => IsDetailsShown = false);

    /// <inheritdoc />
    public IRelayCommand ShowDetailsCommand => showDetails ??= new RelayCommand(() => IsDetailsShown = true);

    /// <inheritdoc />
    public bool IsOverviewShown => !IsDetailsShown;

    /// <inheritdoc />
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsOverviewShown))]
    public partial bool IsDetailsShown { get; private set; }

    /// <inheritdoc />
    [ObservableProperty]
    public partial bool IsLoading { get; private set; }

    /// <inheritdoc />
    [ObservableProperty]
    public partial string? ErrorMessage { get; private set; }

    /// <inheritdoc />
    [ObservableProperty]
    public partial StoreGameDetails? Details { get; private set; }

    /// <inheritdoc />
    [ObservableProperty]
    public partial Bitmap? Banner { get; private set; }

    /// <inheritdoc />
    [ObservableProperty]
    public partial Bitmap? Logo { get; private set; }

    /// <inheritdoc />
    [ObservableProperty]
    public partial IMediaGallery? Gallery { get; private set; }

    /// <inheritdoc />
    [ObservableProperty]
    public partial IDescription? About { get; private set; }

    /// <inheritdoc />
    public IGameReviews Reviews { get; } = new GameReviews(entry.AppId, store, images, videos);

    /// <inheritdoc />
    public IReadOnlyList<string> Tags => (Details?.Game.TagIds ?? []).Select(tags.Name).OfType<string>().ToList();

    /// <inheritdoc />
    public string RatingText => Details?.Game switch
    {
        null => string.Empty,
        { ReviewLabel: string label, ReviewCount: > 0 } game => $"{label} ({game.RatingText} reviews positive)",
        _ => "No reviews"
    };

    /// <inheritdoc />
    public string ReleaseText => Details?.ReleaseDate?.ToString("d MMM yyyy", CultureInfo.InvariantCulture) ?? "-";

    /// <inheritdoc />
    public string DeveloperText => Join(Details?.Developers);

    /// <inheritdoc />
    public string PublisherText => Join(Details?.Publishers);

    /// <inheritdoc />
    public string PriceText => Details?.Price ?? "-";

    /// <inheritdoc />
    public bool IsDiscounted => Details is { DiscountPercent: > 0, OriginalPrice: not null };

    /// <inheritdoc />
    public string DiscountText => IsDiscounted ? string.Create(CultureInfo.InvariantCulture, $"-{Details!.DiscountPercent}%") : string.Empty;

    /// <inheritdoc />
    public string OriginalPriceText => IsDiscounted ? Details!.OriginalPrice! : string.Empty;

    /// <inheritdoc />
    public string DiscountEndText => IsDiscounted && Details!.DiscountEnds is DateTimeOffset ends
        ? $"Sale ends {ends.ToLocalTime().ToString("d MMM yyyy", CultureInfo.InvariantCulture)}"
        : string.Empty;

    /// <inheritdoc />
    public string PlatformsText => Join(Details?.Platforms, string.Empty);

    /// <inheritdoc />
    public string DeckText => Details?.DeckStatus ?? string.Empty;

    /// <inheritdoc />
    public string PlayersText => Join(Details?.PlayerModes, string.Empty);

    /// <inheritdoc />
    public string FeaturesText => Join(Details?.Features, string.Empty);

    /// <inheritdoc />
    public string InterfaceLanguagesText => Join(Details?.InterfaceLanguages, string.Empty);

    /// <inheritdoc />
    public string AudioLanguagesText => Join(Details?.AudioLanguages, string.Empty);

    /// <inheritdoc />
    public string SubtitleLanguagesText => Details is { } shown && !shown.SubtitleLanguages.Order().SequenceEqual(shown.InterfaceLanguages.Order())
        ? Join(shown.SubtitleLanguages, string.Empty)
        : string.Empty;

    /// <inheritdoc />
    public Uri StoreUrl => new($"https://store.steampowered.com/app/{entry.AppId}/");

    /// <inheritdoc />
    public void StoreOpened()
        => storeOpened?.Invoke(entry);

    /// <inheritdoc />
    public Task Load(CancellationToken cancellation = default)
        => Task.WhenAll(Reviews.Load(cancellation), Read(cancellation));

    /// <inheritdoc />
    public void Close()
    {
        Reviews.Dispose();
        IMediaGallery? gallery = Gallery;
        Gallery = null;
        gallery?.Dispose();
        IDescription? about = About;
        About = null;
        about?.Dispose();
    }

    private async Task Read(CancellationToken cancellation = default)
    {
        IsLoading = true;
        try
        {
            Details = await store.GetDetails(entry.AppId, country, cancellation);
            OnPropertyChanged(string.Empty);
            if (Details is null)
            {
                ErrorMessage = "The Steam store has no page for this game any more.";
                return;
            }

            IsLoading = false;
            cancellation.ThrowIfCancellationRequested();
            Gallery = Details.Media.Count > 0 ? new MediaGallery(Details.Media, images, videos) : null;
            About = Details.DescriptionMarkup.Length > 0 ? new Description(new DescriptionParser().Parse(Details.DescriptionMarkup), images, videos) : null;
            await ShowBanner(Details, cancellation);

            await Task.WhenAll(Gallery?.LoadThumbnails(cancellation) ?? Task.CompletedTask, About?.Load(cancellation) ?? Task.CompletedTask);
        }
        catch (OperationCanceledException) when (cancellation.IsCancellationRequested)
        {
        }
        catch (SteamStoreException exception)
        {
            ErrorMessage = exception.Message;
        }
        finally
        {
            IsLoading = false;
        }
    }

    private async Task ShowBanner(StoreGameDetails shown, CancellationToken cancellation = default)
    {
        Bitmap? logo = shown.LogoUrl is string lettering ? await images.Load(lettering, cancellation) : null;

        // Without the lettering to lay over the art, the small banner stands in for both, as it carries the title.
        bool isUntitled = shown.LogoUrl is not null && logo is null;
        string? banner = isUntitled ? shown.HeaderLargeUrl ?? shown.HeaderUrl ?? shown.BannerUrl : shown.BannerUrl;
        Logo = logo;
        Banner = banner is null ? null : await images.Load(banner, cancellation);
    }

    private string Join(IReadOnlyList<string>? names, string empty = "-")
        => names is { Count: > 0 } ? string.Join(", ", names) : empty;
}
