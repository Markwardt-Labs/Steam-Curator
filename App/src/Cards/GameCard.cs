namespace Markwardt.SteamCurator;

/// <summary>One game in a grid, shown as a loading block until everything on it has been read.</summary>
internal interface IGameCard : INotifyPropertyChanged
{
    /// <summary>Gets the game.</summary>
    IGameEntry Entry { get; }

    /// <summary>Gets why the game is shown, such as what it was suggested for, or empty.</summary>
    string Note { get; }

    /// <summary>Gets whether the card is only the game's poster, rather than its details.</summary>
    bool IsPoster { get; }

    /// <summary>
    /// Gets or sets the command that has suggestions be less like the game, or null where the game is not suggested.
    /// </summary>
    IRelayCommand? LessCommand { get; set; }

    /// <summary>Gets or sets what heads the section of the grid that the card starts, or null if it starts none.</summary>
    SectionHeader? Heading { get; set; }

    /// <summary>Gets whether the store's description and pictures have been asked for.</summary>
    bool IsDescribed { get; }

    /// <summary>Gets whether the card is still waiting for something it is to show.</summary>
    bool IsLoading { get; }

    /// <summary>Gets the one paragraph summary, or the full description where the store has no summary.</summary>
    string Description { get; }

    /// <summary>Gets the picture that stands for the game, once downloaded: its banner, or on a poster card its poster.</summary>
    Bitmap? Banner { get; }

    /// <summary>Gets the screenshots, of which a poster card has none.</summary>
    ObservableCollection<Bitmap> Screenshots { get; }

    /// <summary>Downloads the pictures and then shows them with what the store says. Only the first call counts.</summary>
    /// <param name="details">The store's information.</param>
    /// <returns>A task that completes when everything available is shown.</returns>
    Task Describe(StoreGameDetails details);

    /// <summary>
    /// Brings a described card up to date, as it is and without going back to loading. New pictures take the place of
    /// the old only once all of them have been downloaded.
    /// </summary>
    /// <param name="details">What the store says now.</param>
    /// <returns>A task that completes when the card is up to date.</returns>
    Task Renew(StoreGameDetails details);

    /// <summary>Goes back to loading, for a card that is about to be read again.</summary>
    void Expect();

    /// <summary>Shows the card as it is, when there is nothing more to be had.</summary>
    void Settle();

    /// <summary>Abandons any downloading and frees the pictures, once the card is no longer shown.</summary>
    void Release();
}

/// <inheritdoc cref="IGameCard" />
/// <param name="entry">The game.</param>
/// <param name="note">Why the game is shown, or empty.</param>
/// <param name="images">Downloads the pictures.</param>
/// <param name="isPoster">Whether the card is only the game's poster.</param>
internal sealed partial class GameCard(IGameEntry entry, string note, IImageLoader images, bool isPoster = false) : ObservableObject, IGameCard
{
    private readonly CancellationTokenSource lifetime = new();
    private readonly int screenshotCount = 3;
    private readonly int screenshotWidth = 240;
    private readonly int posterWidth = 300;

    // The latest showing, which the next one follows, and what it was of.
    private Task showing = Task.CompletedTask;
    private StoreGameDetails? shown;

    /// <inheritdoc />
    public IGameEntry Entry => entry;

    /// <inheritdoc />
    public string Note => note;

    /// <inheritdoc />
    public bool IsPoster => isPoster;

    /// <inheritdoc />
    [ObservableProperty]
    public partial SectionHeader? Heading { get; set; }

    /// <inheritdoc />
    [ObservableProperty]
    public partial IRelayCommand? LessCommand { get; set; }

    /// <inheritdoc />
    public bool IsDescribed { get; private set; }

    /// <inheritdoc />
    [ObservableProperty]
    public partial bool IsLoading { get; private set; } = true;

    /// <inheritdoc />
    [ObservableProperty]
    public partial string Description { get; private set; } = string.Empty;

    /// <inheritdoc />
    [ObservableProperty]
    public partial Bitmap? Banner { get; private set; }

    /// <inheritdoc />
    public ObservableCollection<Bitmap> Screenshots { get; } = [];

    /// <inheritdoc />
    public Task Describe(StoreGameDetails details)
    {
        if (IsDescribed || lifetime.IsCancellationRequested)
        {
            return Task.CompletedTask;
        }

        IsDescribed = true;
        IsLoading = true;
        return showing = Fill(details, lifetime.Token);
    }

    /// <inheritdoc />
    public Task Renew(StoreGameDetails details)
        => IsDescribed && !lifetime.IsCancellationRequested
            ? showing = Update(showing, details, lifetime.Token)
            : Task.CompletedTask;

    /// <inheritdoc />
    public void Expect()
        => IsLoading = true;

    /// <inheritdoc />
    public void Settle()
        => IsLoading = false;

    /// <inheritdoc />
    public void Release()
    {
        lifetime.Cancel();

        // Taken off the screen before they are freed. Their memory is native, so waiting for the collector would let it pile up.
        List<Bitmap> pictures = [.. Screenshots];
        if (Banner is Bitmap banner)
        {
            pictures.Add(banner);
        }

        Banner = null;
        Screenshots.Clear();
        foreach (Bitmap picture in pictures)
        {
            picture.Dispose();
        }
    }

    private async Task Fill(StoreGameDetails details, CancellationToken cancellation = default)
    {
        if (await Download(details, cancellation) is not { } downloaded)
        {
            return;
        }

        shown = details;
        Description = Summarize(details);
        Banner = downloaded.Banner;
        foreach (Bitmap picture in downloaded.Screenshots.OfType<Bitmap>())
        {
            Screenshots.Add(picture);
        }

        IsLoading = false;
    }

    private async Task Update(Task before, StoreGameDetails details, CancellationToken cancellation = default)
    {
        await before;
        if (cancellation.IsCancellationRequested || shown is not StoreGameDetails previous)
        {
            return;
        }

        Description = Summarize(details);
        if (PictureUrls(previous).SequenceEqual(PictureUrls(details)))
        {
            shown = details;
            return;
        }

        if (await Download(details, cancellation) is not { } downloaded)
        {
            return;
        }

        // A picture that could not be had leaves the old ones, which are better than a gap.
        (Bitmap? banner, List<Bitmap?> screenshots) = downloaded;
        if ((banner is null && MainUrl(details) is not null) || screenshots.Contains(null))
        {
            banner?.Dispose();
            foreach (Bitmap? picture in screenshots)
            {
                picture?.Dispose();
            }

            return;
        }

        shown = details;
        List<Bitmap> replaced = [.. Screenshots];
        if (Banner is Bitmap old)
        {
            replaced.Add(old);
        }

        Banner = banner;
        List<Bitmap> pictures = screenshots.OfType<Bitmap>().ToList();
        for (int index = 0; index < pictures.Count; index++)
        {
            if (index < Screenshots.Count)
            {
                Screenshots[index] = pictures[index];
            }
            else
            {
                Screenshots.Add(pictures[index]);
            }
        }

        while (Screenshots.Count > pictures.Count)
        {
            Screenshots.RemoveAt(Screenshots.Count - 1);
        }

        foreach (Bitmap picture in replaced)
        {
            picture.Dispose();
        }
    }

    // All at once, since the card is shown only when the last of them has arrived. Null once the card is released.
    private async Task<(Bitmap? Banner, List<Bitmap?> Screenshots)?> Download(StoreGameDetails details, CancellationToken cancellation = default)
    {
        Task<Bitmap?> banner = isPoster ? DownloadPoster(details, cancellation) : DownloadHeader(details, cancellation);
        List<Task<Bitmap?>> screenshots = ScreenshotUrls(details)
            .Select(url => images.LoadThumbnail(url, screenshotWidth, cancellation))
            .ToList();
        List<Task<Bitmap?>> downloads = [banner, .. screenshots];
        try
        {
            await Task.WhenAll(downloads);
        }
        catch (OperationCanceledException) when (cancellation.IsCancellationRequested)
        {
        }

        if (cancellation.IsCancellationRequested)
        {
            foreach (Task<Bitmap?> download in downloads.Where(x => x.IsCompletedSuccessfully))
            {
                (await download)?.Dispose();
            }

            return null;
        }

        return (await banner, [.. await Task.WhenAll(screenshots)]);
    }

    // A game without a poster, or whose poster cannot be had, is stood for by its banner.
    private async Task<Bitmap?> DownloadPoster(StoreGameDetails details, CancellationToken cancellation = default)
        => (details.PosterUrl is string poster ? await images.LoadThumbnail(poster, posterWidth, cancellation) : null)
            ?? await DownloadHeader(details, cancellation);

    private Task<Bitmap?> DownloadHeader(StoreGameDetails details, CancellationToken cancellation = default)
        => Header(details) is string header ? images.Load(header, cancellation) : Task.FromResult<Bitmap?>(null);

    private string? Header(StoreGameDetails details)
        => details.HeaderUrl ?? details.BannerUrl;

    private string? MainUrl(StoreGameDetails details)
        => isPoster ? details.PosterUrl ?? Header(details) : Header(details);

    private IEnumerable<string> ScreenshotUrls(StoreGameDetails details)
        => isPoster ? [] : details.ScreenshotUrls.Take(screenshotCount);

    private IEnumerable<string?> PictureUrls(StoreGameDetails details)
        => ScreenshotUrls(details).Prepend(MainUrl(details));

    private string Summarize(StoreGameDetails details)
        => details.ShortDescription.Length > 0 ? details.ShortDescription : details.Description.ReplaceLineEndings(" ");
}
