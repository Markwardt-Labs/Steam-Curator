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

    /// <summary>Gets the address of the game's store page.</summary>
    Uri StoreUrl { get; }

    /// <summary>Gets the command that leaves the screen for the list it was opened from.</summary>
    IRelayCommand BackCommand { get; }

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
/// <param name="back">Leaves the screen.</param>
internal sealed partial class GameDetails(IGameEntry entry, ISteamStore store, IImageLoader images, ITagFilter tags, IVideoPlayer videos, string country, Action back) : ObservableObject, IGameDetails
{
    private IRelayCommand? showOverview;
    private IRelayCommand? showDetails;

    /// <inheritdoc />
    public IGameEntry Entry => entry;

    /// <inheritdoc />
    public IRelayCommand BackCommand { get; } = new RelayCommand(back);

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
    public Uri StoreUrl => new($"https://store.steampowered.com/app/{entry.AppId}/");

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
            if (Details.BannerUrl is string banner)
            {
                Banner = await images.Load(banner, cancellation);
            }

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

    private string Join(IReadOnlyList<string>? names)
        => names is { Count: > 0 } ? string.Join(", ", names) : "-";
}
