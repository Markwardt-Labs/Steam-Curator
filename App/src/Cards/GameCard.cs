namespace Markwardt.SteamCurator;

/// <summary>One game in a grid. What the entry knows shows at once; the rest follows when the store has been read.</summary>
internal interface IGameCard : INotifyPropertyChanged
{
    /// <summary>Gets the game.</summary>
    IGameEntry Entry { get; }

    /// <summary>Gets why the game is shown, such as what it was suggested for, or empty.</summary>
    string Note { get; }

    /// <summary>Gets whether the store's description and pictures have been asked for.</summary>
    bool IsDescribed { get; }

    /// <summary>Gets the one paragraph summary, or the full description where the store has no summary.</summary>
    string Description { get; }

    /// <summary>Gets the banner graphic, once downloaded.</summary>
    Bitmap? Banner { get; }

    /// <summary>Gets the screenshots downloaded so far.</summary>
    ObservableCollection<Bitmap> Screenshots { get; }

    /// <summary>Shows what the store says about the game and downloads its pictures. Only the first call counts.</summary>
    /// <param name="details">The store's information.</param>
    /// <returns>A task that completes when everything available is shown.</returns>
    Task Describe(StoreGameDetails details);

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
        Description = details.ShortDescription.Length > 0 ? details.ShortDescription : details.Description.ReplaceLineEndings(" ");
        try
        {
            if ((details.HeaderUrl ?? details.BannerUrl) is string header)
            {
                Bitmap? banner = await images.Load(header, cancellation);
                cancellation.ThrowIfCancellationRequested();
                Banner = banner;
            }

            foreach (string url in details.ScreenshotUrls.Take(screenshotCount))
            {
                Bitmap? screenshot = await images.LoadThumbnail(url, screenshotWidth, cancellation);
                cancellation.ThrowIfCancellationRequested();
                if (screenshot is not null)
                {
                    Screenshots.Add(screenshot);
                }
            }
        }
        catch (OperationCanceledException) when (cancellation.IsCancellationRequested)
        {
        }
    }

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
