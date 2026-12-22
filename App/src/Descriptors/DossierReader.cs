namespace Markwardt.SteamCurator;

/// <summary>Reads what a game is described from, keeping it so that it is only read once.</summary>
internal interface IDossierReader
{
    /// <summary>Reads what is kept of games, and from the store what is not.</summary>
    /// <param name="account">The account name.</param>
    /// <param name="appIds">The games.</param>
    /// <param name="country">The two letter country code the store is viewed from.</param>
    /// <param name="cancellation">Abandons the read.</param>
    /// <returns>What was read, leaving out games the store says nothing of.</returns>
    /// <exception cref="SteamStoreException">The store could not be read.</exception>
    Task<IReadOnlyDictionary<uint, GameDossier>> Read(string account, IReadOnlyList<uint> appIds, string country, CancellationToken cancellation = default);
}

/// <inheritdoc />
/// <param name="store">Reads games and their reviews.</param>
/// <param name="kept">Keeps what was read.</param>
/// <param name="clock">Tells how old what is kept is.</param>
internal sealed class DossierReader(ISteamStore store, IDescriptorStore kept, TimeProvider clock) : IDossierReader
{
    private readonly TimeSpan lifetime = TimeSpan.FromDays(90);
    private readonly int aboutLength = 2500;
    private readonly int reviewLength = 2000;
    private readonly int reviewsAsked = 20;
    private readonly int reviewsKept = 8;

    // A shorter review seldom says much about what is in a game.
    private readonly int substantialLength = 400;
    private readonly int tagsKept = 20;
    private readonly Regex markup = new(@"\[/?[a-zA-Z0-9*]+[^\]]*\]", RegexOptions.Compiled);
    private readonly Regex space = new(@"\s+", RegexOptions.Compiled);
    // Shared by every read there is at once, so that Steam is asked no faster however many requests are being prepared.
    private readonly SemaphoreSlim gate = new(8, 8);
    private Dictionary<int, string>? tagNames;

    /// <inheritdoc />
    public async Task<IReadOnlyDictionary<uint, GameDossier>> Read(string account, IReadOnlyList<uint> appIds, string country, CancellationToken cancellation = default)
    {
        Dictionary<uint, GameDossier> found = new(await kept.LoadDossiers(account, appIds, cancellation));
        DateTimeOffset oldest = clock.GetUtcNow() - lifetime;
        List<uint> missing = appIds.Where(x => !found.TryGetValue(x, out GameDossier? dossier) || dossier.Read < oldest).Distinct().ToList();
        if (missing.Count == 0)
        {
            return found;
        }

        tagNames ??= (await store.GetTags(cancellation)).ToDictionary(x => x.Id, x => x.Name);
        IReadOnlyList<StoreGameDetails> games = await store.GetCards(missing, country, cancellation);
        GameDossier[] read = await Task.WhenAll(games.Select(async details =>
        {
            await gate.WaitAsync(cancellation);
            try
            {
                return new GameDossier
                {
                    Game = details.Game,
                    Summary = details.ShortDescription,
                    About = Cut(details.Description, aboutLength),
                    ContentNote = Cut(details.ContentNote, reviewLength),
                    Tags = details.Game.TagIds.Take(tagsKept).Select(x => tagNames.GetValueOrDefault(x)).OfType<string>().ToList(),
                    PositiveReviews = await Reviews(details.Game.AppId, ReviewKind.Positive, cancellation),
                    NegativeReviews = await Reviews(details.Game.AppId, ReviewKind.Negative, cancellation),
                    Read = clock.GetUtcNow()
                };
            }
            finally
            {
                gate.Release();
            }
        }));
        await kept.SaveDossiers(account, read, cancellation);
        foreach (GameDossier dossier in read)
        {
            found[dossier.Game.AppId] = dossier;
        }

        return found;
    }

    // The most helpful that say enough come first, in the store's order of helpfulness, then the longest of the rest. Jokes
    // are voted up too, but are voted funny more often than helpful.
    private async Task<IReadOnlyList<string>> Reviews(uint appId, ReviewKind kind, CancellationToken cancellation = default)
    {
        StoreReviewPage page = await store.GetReviews(new() { AppId = appId, Kind = kind, Count = reviewsAsked }, cancellation);
        List<StoreReview> finished = page.Reviews.Where(x => !x.IsEarlyAccess).ToList();
        List<(string Text, bool IsSubstantial)> reviews = (finished.Count > 0 ? finished : page.Reviews)
            .Select(x => (Text: space.Replace(markup.Replace(x.Text, " "), " ").Trim(), IsHelpful: x.FunnyVotes <= x.HelpfulVotes))
            .Where(x => x.Text.Length > 0)
            .Select(x => (x.Text, x.IsHelpful && x.Text.Length >= substantialLength))
            .ToList();
        return reviews.Where(x => x.IsSubstantial)
            .Concat(reviews.Where(x => !x.IsSubstantial).OrderByDescending(x => x.Text.Length))
            .Take(reviewsKept)
            .Select(x => Cut(x.Text, reviewLength))
            .ToList();
    }

    private string Cut(string text, int length)
        => text.Length <= length ? text : text[..length];
}
