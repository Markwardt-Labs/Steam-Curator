namespace Markwardt.SteamCurator;

/// <summary>The reviews shown on a game's information screen: the positive ones and the negative ones, each most helpful first.</summary>
internal interface IGameReviews : IDisposable
{
    /// <summary>Raised when either column has turned to another page than the first or back from one.</summary>
    event Action? Turned;

    /// <summary>Gets the reviews that recommend the game.</summary>
    IReviewColumn Positive { get; }

    /// <summary>Gets the reviews that do not recommend the game.</summary>
    IReviewColumn Negative { get; }

    /// <summary>Reads the first page of each column.</summary>
    /// <param name="cancellation">Abandons this and all later reading.</param>
    /// <returns>A task that completes when both pages are shown or could not be read.</returns>
    Task Load(CancellationToken cancellation = default);
}

/// <inheritdoc cref="IGameReviews" />
internal sealed class GameReviews : IGameReviews
{
    /// <summary>Initializes a new instance of the <see cref="GameReviews"/> class.</summary>
    /// <param name="appId">The game.</param>
    /// <param name="store">Reads the reviews.</param>
    /// <param name="images">Downloads the pictures in them.</param>
    /// <param name="videos">Plays the clips in them.</param>
    public GameReviews(uint appId, ISteamStore store, IImageLoader images, IVideoPlayer videos)
    {
        Positive = new ReviewColumn(appId, ReviewKind.Positive, store, images, videos);
        Negative = new ReviewColumn(appId, ReviewKind.Negative, store, images, videos);
        Positive.Turned += () => Turned?.Invoke();
        Negative.Turned += () => Turned?.Invoke();
    }

    /// <inheritdoc />
    public event Action? Turned;

    /// <inheritdoc />
    public IReviewColumn Positive { get; }

    /// <inheritdoc />
    public IReviewColumn Negative { get; }

    /// <inheritdoc />
    public Task Load(CancellationToken cancellation = default)
        => Task.WhenAll(Positive.Load(cancellation), Negative.Load(cancellation));

    /// <inheritdoc />
    public void Dispose()
    {
        Positive.Dispose();
        Negative.Dispose();
    }
}
