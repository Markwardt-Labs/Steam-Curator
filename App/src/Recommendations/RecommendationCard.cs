namespace Markwardt.SteamCurator;

/// <summary>One suggested game in the grid.</summary>
internal interface IRecommendationCard : INotifyPropertyChanged
{
    /// <summary>Gets the game.</summary>
    IGameEntry Entry { get; }

    /// <summary>Gets the one paragraph summary, or the full description where the store has no summary.</summary>
    string Description { get; }

    /// <summary>Gets the most relevant tag names.</summary>
    string TagsText { get; }

    /// <summary>Gets which appraised games led to the suggestion.</summary>
    string SimilarText { get; }

    /// <summary>Gets the banner graphic, once downloaded.</summary>
    Bitmap? Banner { get; }

    /// <summary>Gets the screenshots downloaded so far.</summary>
    ObservableCollection<Bitmap> Screenshots { get; }

    /// <summary>Downloads the banner and screenshots.</summary>
    /// <param name="cancellation">Abandons the downloads.</param>
    /// <returns>A task that completes when everything available is shown.</returns>
    Task LoadPictures(CancellationToken cancellation = default);
}

/// <inheritdoc cref="IRecommendationCard" />
internal sealed partial class RecommendationCard : ObservableObject, IRecommendationCard
{
    private readonly StoreGameDetails details;
    private readonly IImageLoader images;
    private readonly int screenshotCount = 3;
    private readonly int screenshotWidth = 240;

    /// <summary>Initializes a new instance of the <see cref="RecommendationCard"/> class.</summary>
    /// <param name="entry">The game.</param>
    /// <param name="details">The store's information.</param>
    /// <param name="similarTo">The appraised games it is similar to.</param>
    /// <param name="tags">Names the tags.</param>
    /// <param name="images">Downloads the pictures.</param>
    public RecommendationCard(IGameEntry entry, StoreGameDetails details, IReadOnlyList<string> similarTo, ITagFilter tags, IImageLoader images)
    {
        Entry = entry;
        this.details = details;
        this.images = images;
        TagsText = string.Join(", ", details.Game.TagIds.Select(tags.Name).OfType<string>().Take(6));
        SimilarText = similarTo.Count switch
        {
            0 => string.Empty,
            1 => $"Similar to {similarTo[0]}",
            _ => $"Similar to {similarTo[0]} and {similarTo.Count - 1} more"
        };
    }

    /// <inheritdoc />
    public IGameEntry Entry { get; }

    /// <inheritdoc />
    public string Description => details.ShortDescription.Length > 0 ? details.ShortDescription : details.Description.ReplaceLineEndings(" ");

    /// <inheritdoc />
    public string TagsText { get; }

    /// <inheritdoc />
    public string SimilarText { get; }

    /// <inheritdoc />
    [ObservableProperty]
    public partial Bitmap? Banner { get; private set; }

    /// <inheritdoc />
    public ObservableCollection<Bitmap> Screenshots { get; } = [];

    /// <inheritdoc />
    public async Task LoadPictures(CancellationToken cancellation = default)
    {
        try
        {
            if ((details.HeaderUrl ?? details.BannerUrl) is string banner)
            {
                Banner = await images.Load(banner, cancellation);
            }

            foreach (string url in details.ScreenshotUrls.Take(screenshotCount))
            {
                if (await images.LoadThumbnail(url, screenshotWidth, cancellation) is Bitmap screenshot)
                {
                    Screenshots.Add(screenshot);
                }
            }
        }
        catch (OperationCanceledException) when (cancellation.IsCancellationRequested)
        {
        }
    }
}
