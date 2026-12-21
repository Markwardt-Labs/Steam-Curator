namespace Markwardt.SteamCurator;

/// <summary>What the user's games say about the tags they like and dislike, as the last search found it, and the tags the user pinned.</summary>
internal interface IRecommendationTaste : INotifyPropertyChanged
{
    /// <summary>Raised when the user changes what is pinned.</summary>
    event Action? Changed;

    /// <summary>Gets the tags the user's games lean most toward liking, as of the last search.</summary>
    IReadOnlyList<ITasteTag> Liked { get; }

    /// <summary>Gets the tags the user's games lean most toward disliking, as of the last search.</summary>
    IReadOnlyList<ITasteTag> Disliked { get; }

    /// <summary>Gets the tags the user pinned.</summary>
    IReadOnlyList<ITasteTag> Pinned { get; }

    /// <summary>Gets whether a search has found any tag the games lean toward.</summary>
    bool HasLearned { get; }

    /// <summary>Gets whether any tag is pinned.</summary>
    bool HasPinned { get; }

    /// <summary>Gets or sets the text tags are searched for by.</summary>
    string Search { get; set; }

    /// <summary>Gets the tags found by <see cref="Search"/>, to pin.</summary>
    IReadOnlyList<ITasteMatch> Matches { get; }

    /// <summary>Gets what the user pinned, true for liked and false for disliked.</summary>
    IReadOnlyDictionary<int, bool> Pins { get; }

    /// <summary>Gets what is pinned, or <c>Learned</c> if nothing is.</summary>
    string Summary { get; }

    /// <summary>Gets the command that unpins every tag.</summary>
    IRelayCommand ResetCommand { get; }

    /// <summary>Replaces the tags that can be named and searched.</summary>
    /// <param name="tags">The tags.</param>
    void SetTags(IReadOnlyList<StoreTag> tags);

    /// <summary>Takes in what a search found of the user's taste.</summary>
    /// <param name="liked">The tags leaning toward liking.</param>
    /// <param name="disliked">The tags leaning toward disliking.</param>
    void Learn(IReadOnlyList<TagLean> liked, IReadOnlyList<TagLean> disliked);

    /// <summary>Unpins every tag and forgets what was learned and searched, without raising <see cref="Changed"/>.</summary>
    void Reset();
}

/// <inheritdoc cref="IRecommendationTaste" />
internal sealed partial class RecommendationTaste : ObservableObject, IRecommendationTaste
{
    private readonly int matchLimit = 8;
    private readonly Dictionary<int, string> names = [];
    private readonly Dictionary<int, bool> pins = [];
    private IReadOnlyList<TagLean> likedLeans = [];
    private IReadOnlyList<TagLean> dislikedLeans = [];

    /// <summary>Initializes a new instance of the <see cref="RecommendationTaste"/> class.</summary>
    public RecommendationTaste()
        => ResetCommand = new RelayCommand(Restore);

    /// <inheritdoc />
    public event Action? Changed;

    /// <inheritdoc />
    [ObservableProperty]
    public partial IReadOnlyList<ITasteTag> Liked { get; private set; } = [];

    /// <inheritdoc />
    [ObservableProperty]
    public partial IReadOnlyList<ITasteTag> Disliked { get; private set; } = [];

    /// <inheritdoc />
    [ObservableProperty]
    public partial IReadOnlyList<ITasteTag> Pinned { get; private set; } = [];

    /// <inheritdoc />
    public bool HasLearned => Liked.Count > 0 || Disliked.Count > 0;

    /// <inheritdoc />
    public bool HasPinned => pins.Count > 0;

    /// <inheritdoc />
    [ObservableProperty]
    public partial string Search { get; set; } = string.Empty;

    /// <inheritdoc />
    [ObservableProperty]
    public partial IReadOnlyList<ITasteMatch> Matches { get; private set; } = [];

    /// <inheritdoc />
    public IReadOnlyDictionary<int, bool> Pins => new Dictionary<int, bool>(pins);

    /// <inheritdoc />
    public string Summary
    {
        get
        {
            List<string> parts = [];
            if (pins.Any(x => x.Value))
            {
                parts.Add($"{pins.Count(x => x.Value)} Liked");
            }

            if (pins.Any(x => !x.Value))
            {
                parts.Add($"{pins.Count(x => !x.Value)} Disliked");
            }

            return parts.Count == 0 ? "Learned" : string.Join(", ", parts);
        }
    }

    /// <inheritdoc />
    public IRelayCommand ResetCommand { get; }

    /// <inheritdoc />
    public void SetTags(IReadOnlyList<StoreTag> tags)
    {
        names.Clear();
        foreach (StoreTag tag in tags)
        {
            names[tag.Id] = tag.Name;
        }

        Refresh();
    }

    /// <inheritdoc />
    public void Learn(IReadOnlyList<TagLean> liked, IReadOnlyList<TagLean> disliked)
    {
        likedLeans = liked;
        dislikedLeans = disliked;
        Refresh();
    }

    /// <inheritdoc />
    public void Reset()
    {
        pins.Clear();
        likedLeans = [];
        dislikedLeans = [];
        Search = string.Empty;
        Refresh();
    }

    partial void OnSearchChanged(string value)
        => FindMatches();

    private void Restore()
    {
        pins.Clear();
        Refresh();
        Changed?.Invoke();
    }

    private void Pin(int tagId, bool isLiked)
    {
        pins[tagId] = isLiked;
        Refresh();
        Changed?.Invoke();
    }

    private void Forget(int tagId)
    {
        pins.Remove(tagId);
        Refresh();
        Changed?.Invoke();
    }

    private void Refresh()
    {
        Liked = Listed(likedLeans);
        Disliked = Listed(dislikedLeans);
        Pinned = [.. pins.Where(x => names.ContainsKey(x.Key)).OrderBy(x => names[x.Key], StringComparer.CurrentCultureIgnoreCase)
            .Select(x => new TasteTag(x.Key, names[x.Key], x.Value ? "Pinned as liked" : "Pinned as disliked", true, () => Forget(x.Key)))];
        OnPropertyChanged(nameof(HasLearned));
        OnPropertyChanged(nameof(HasPinned));
        OnPropertyChanged(nameof(Summary));
        FindMatches();
    }

    private List<ITasteTag> Listed(IReadOnlyList<TagLean> leans)
        => [.. leans.Where(x => names.ContainsKey(x.TagId)).Select(x => new TasteTag(
            x.TagId,
            names[x.TagId],
            x.IsPinned ? (x.Weight > 0 ? "Pinned as liked" : "Pinned as disliked") : string.Create(CultureInfo.InvariantCulture, $"Your games lean {(x.Weight > 0 ? "toward" : "away from")} it ({x.Weight:+0.00;-0.00})"),
            x.IsPinned,
            () => Forget(x.TagId)))];

    private void FindMatches()
    {
        string term = Search.Trim();
        Matches = term.Length == 0
            ? []
            : [.. names.Where(x => x.Value.Contains(term, StringComparison.CurrentCultureIgnoreCase))
                .OrderByDescending(x => x.Value.StartsWith(term, StringComparison.CurrentCultureIgnoreCase))
                .ThenBy(x => x.Value, StringComparer.CurrentCultureIgnoreCase)
                .Take(matchLimit)
                .Select(x => new TasteMatch(
                    x.Key, x.Value, pins.TryGetValue(x.Key, out bool isLiked) && isLiked, pins.TryGetValue(x.Key, out bool wasLiked) && !wasLiked, () => Pin(x.Key, true), () => Pin(x.Key, false)))];
    }
}
