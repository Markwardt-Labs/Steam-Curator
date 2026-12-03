namespace Markwardt.SteamCurator;

/// <summary>One game in a grid, shown as a loading block until everything on it has been read.</summary>
internal interface IGameCard : INotifyPropertyChanged
{
    /// <summary>Gets the game.</summary>
    IGameEntry Entry { get; }

    /// <summary>Gets why the game is shown, such as what it was suggested for, or empty.</summary>
    string Note { get; }

    /// <summary>Gets whether the store's description and pictures have been asked for.</summary>
    bool IsDescribed { get; }

    /// <summary>Gets whether the card is still waiting for something it is to show.</summary>
    bool IsLoading { get; }

    /// <summary>Gets the one paragraph summary, or the full description where the store has no summary.</summary>
    string Description { get; }

    /// <summary>Gets the banner graphic, once downloaded.</summary>
    Bitmap? Banner { get; }

    /// <summary>Gets the screenshots.</summary>
    ObservableCollection<Bitmap> Screenshots { get; }

    /// <summary>Downloads the pictures and then shows them with what the store says. Only the first call counts.</summary>
    /// <param name="details">The store's information.</param>
    /// <returns>A task that completes when everything available is shown.</returns>
    Task Describe(StoreGameDetails details);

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
internal sealed partial class GameCard(IGameEntry entry, string note, IImageLoader images) : ObservableObject, IGameCard
{
    private readonly CancellationTokenSource lifetime = new();
    private readonly int screenshotCount = 3;
    private readonly int screenshotWidth = 240;

    /// <inheritdoc />
    public IGameEntry Entry => entry;

    /// <inheritdoc />
    public string Note => note;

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
    public async Task Describe(StoreGameDetails details)
    {
        CancellationToken cancellation = lifetime.Token;
        if (IsDescribed || cancellation.IsCancellationRequested)
        {
            return;
        }

        IsDescribed = true;
        IsLoading = true;

        // All at once, since the card is shown only when the last of them has arrived.
        Task<Bitmap?> banner = (details.HeaderUrl ?? details.BannerUrl) is string header
            ? images.Load(header, cancellation)
            : Task.FromResult<Bitmap?>(null);
        List<Task<Bitmap?>> screenshots = details.ScreenshotUrls
            .Take(screenshotCount)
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

            return;
        }

        Description = details.ShortDescription.Length > 0 ? details.ShortDescription : details.Description.ReplaceLineEndings(" ");
        Banner = await banner;
        foreach (Task<Bitmap?> screenshot in screenshots)
        {
            if (await screenshot is Bitmap picture)
            {
                Screenshots.Add(picture);
            }
        }

        IsLoading = false;
    }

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
}
