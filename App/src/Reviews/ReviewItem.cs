namespace Markwardt.SteamCurator;

/// <summary>One review as the information screen words it.</summary>
internal interface IReviewItem : INotifyPropertyChanged, IDisposable
{
    /// <summary>Gets whether the reviewer recommends the game.</summary>
    bool IsRecommended { get; }

    /// <summary>Gets the reviewer's verdict in words.</summary>
    string Verdict { get; }

    /// <summary>Gets how long the reviewer has played.</summary>
    string PlayedText { get; }

    /// <summary>Gets when the review was written and last edited.</summary>
    string DateText { get; }

    /// <summary>Gets what is worth knowing about how the review came to be.</summary>
    IReadOnlyList<string> Badges { get; }

    /// <summary>Gets what was written.</summary>
    IDescription Body { get; }

    /// <summary>Gets whether the review is long enough to be cut short until asked for.</summary>
    bool IsLong { get; }

    /// <summary>Gets whether all of a long review is shown.</summary>
    bool IsExpanded { get; }

    /// <summary>Gets the most height the review's text takes.</summary>
    double BodyHeight { get; }

    /// <summary>Gets the wording of the button that shows more or less of a long review.</summary>
    string ExpandText { get; }

    /// <summary>Gets the developer's answer, or null for none.</summary>
    IDescription? Response { get; }

    /// <summary>Gets the heading of the developer's answer.</summary>
    string ResponseHeading { get; }

    /// <summary>Gets what others made of the review, and how many reviews its writer has written.</summary>
    string VotesText { get; }

    /// <summary>Gets the address of the review on Steam, which also names the reviewer.</summary>
    Uri Url { get; }

    /// <summary>Gets the command that shows more or less of a long review.</summary>
    IRelayCommand ExpandCommand { get; }

    /// <summary>Downloads any pictures in the text.</summary>
    /// <param name="cancellation">Abandons the downloads.</param>
    /// <returns>A task that completes when every picture that can be had is shown.</returns>
    Task Load(CancellationToken cancellation = default);
}

/// <inheritdoc cref="IReviewItem" />
internal sealed partial class ReviewItem : ObservableObject, IReviewItem
{
    private readonly double collapsedHeight = 168;
    private readonly int longLength = 800;
    private readonly int longLines = 8;
    private readonly StoreReview review;

    /// <summary>Initializes a new instance of the <see cref="ReviewItem"/> class.</summary>
    /// <param name="appId">The reviewed game.</param>
    /// <param name="review">The review.</param>
    /// <param name="images">Downloads the pictures.</param>
    /// <param name="videos">Plays the clips.</param>
    public ReviewItem(uint appId, StoreReview review, IImageLoader images, IVideoPlayer videos)
    {
        this.review = review;
        DescriptionParser parser = new(linksOnlyToSteam: true);
        Body = new Description(parser.Parse(review.Text), images, videos);
        Response = review.Response is string response ? new Description(parser.Parse(response), images, videos) : null;
        string written = review.Text.Trim();
        IsLong = written.Length > longLength || written.Count(x => x == '\n') >= longLines;
        Url = new(string.Create(CultureInfo.InvariantCulture, $"https://steamcommunity.com/profiles/{Uri.EscapeDataString(review.SteamId)}/recommended/{appId}/"));
        ExpandCommand = new RelayCommand(() => IsExpanded = !IsExpanded);
        Badges = Describe();
    }

    /// <inheritdoc />
    public bool IsRecommended => review.IsPositive;

    /// <inheritdoc />
    public string Verdict => review.IsPositive ? "Recommended" : "Not recommended";

    /// <inheritdoc />
    public string PlayedText => review.PlayedMinutesAtReview is int then && then != review.PlayedMinutes
        ? $"{Hours(review.PlayedMinutes)} hrs on record ({Hours(then)} hrs at review time)"
        : $"{Hours(review.PlayedMinutes)} hrs on record";

    /// <inheritdoc />
    public string DateText => Date(review.Updated) == Date(review.Created)
        ? $"Posted {Date(review.Created)}"
        : $"Posted {Date(review.Created)}, edited {Date(review.Updated)}";

    /// <inheritdoc />
    public IReadOnlyList<string> Badges { get; }

    /// <inheritdoc />
    public IDescription Body { get; }

    /// <inheritdoc />
    public bool IsLong { get; }

    /// <inheritdoc />
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(BodyHeight), nameof(ExpandText))]
    public partial bool IsExpanded { get; private set; }

    /// <inheritdoc />
    public double BodyHeight => IsLong && !IsExpanded ? collapsedHeight : double.PositiveInfinity;

    /// <inheritdoc />
    public string ExpandText => IsExpanded ? "Show less" : "Show more";

    /// <inheritdoc />
    public IDescription? Response { get; }

    /// <inheritdoc />
    public string ResponseHeading => review.Responded is DateTimeOffset responded ? $"DEVELOPER RESPONSE, {Date(responded)}" : "DEVELOPER RESPONSE";

    /// <inheritdoc />
    public string VotesText => string.Join(
        " · ",
        new[]
        {
            Counted(review.HelpfulVotes, "found this helpful", "found this helpful"),
            Counted(review.FunnyVotes, "found this funny", "found this funny"),
            Counted(review.Comments, "comment", "comments"),
            Counted(review.ReviewerReviews, "review by this user", "reviews by this user")
        }.OfType<string>());

    /// <inheritdoc />
    public Uri Url { get; }

    /// <inheritdoc />
    public IRelayCommand ExpandCommand { get; }

    /// <inheritdoc />
    public Task Load(CancellationToken cancellation = default)
        => Task.WhenAll(Body.Load(cancellation), Response?.Load(cancellation) ?? Task.CompletedTask);

    /// <inheritdoc />
    public void Dispose()
    {
        Body.Dispose();
        Response?.Dispose();
    }

    private IReadOnlyList<string> Describe()
    {
        List<string> badges = [];
        if (review.IsEarlyAccess)
        {
            badges.Add("Early access review");
        }

        if (!review.IsSteamPurchase)
        {
            badges.Add("Not bought on Steam");
        }

        if (review.IsReceivedForFree)
        {
            badges.Add("Received for free");
        }

        if (review.IsRefunded)
        {
            badges.Add("Refunded");
        }

        if (review.IsSteamDeck)
        {
            badges.Add("Played mostly on Steam Deck");
        }

        if (review.Language.Length > 0 && review.Language != "english")
        {
            badges.Add(LanguageName(review.Language));
        }

        return badges;
    }

    // The store's own names for languages, where they are not simply the English ones.
    private string LanguageName(string language)
        => language switch
        {
            "schinese" => "Simplified Chinese",
            "tchinese" => "Traditional Chinese",
            "koreana" => "Korean",
            "brazilian" => "Brazilian Portuguese",
            "latam" => "Latin American Spanish",
            _ => char.ToUpperInvariant(language[0]) + language[1..]
        };

    private string Hours(int minutes)
        => (minutes / 60.0).ToString("N1", CultureInfo.InvariantCulture);

    private string Date(DateTimeOffset time)
        => time.ToLocalTime().ToString("d MMM yyyy", CultureInfo.InvariantCulture);

    private string? Counted(int count, string one, string many)
        => count > 0 ? string.Create(CultureInfo.InvariantCulture, $"{count:N0} {(count == 1 ? one : many)}") : null;
}
