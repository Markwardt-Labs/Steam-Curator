namespace Markwardt.SteamCurator.Tests;

/// <summary>Runs seed groups with games hidden from them through the app's own search and ordering.</summary>
internal sealed class SeedTrials
{
    // How far down a list a game counts for half of what it would at the top.
    private readonly double half = 40;
    private readonly BenchmarkLibrary library;
    private readonly BenchmarkCache cache;
    private readonly ISteamStore store;
    private readonly Func<IReadOnlyList<uint>, CancellationToken, Task> describe;
    private readonly PairwiseAccuracy accuracy = new();
    private readonly Dictionary<uint, GameDescription> saved;
    private readonly Dictionary<uint, StoreGame> games;

    /// <summary>Initializes a new instance of the <see cref="SeedTrials"/> class.</summary>
    /// <param name="library">The account.</param>
    /// <param name="cache">Keeps what is read and described.</param>
    /// <param name="store">Reads what is not kept.</param>
    /// <param name="listings">The store information of the games the account has descriptions of.</param>
    /// <param name="describe">Has those of some games that are not described yet described into the cache.</param>
    public SeedTrials(BenchmarkLibrary library, BenchmarkCache cache, ISteamStore store, IEnumerable<StoreGame> listings, Func<IReadOnlyList<uint>, CancellationToken, Task> describe)
    {
        this.library = library;
        this.cache = cache;
        this.store = store;
        this.describe = describe;
        saved = library.State.Descriptions.ToDictionary(x => x.AppId);
        games = listings.DistinctBy(x => x.AppId).ToDictionary(x => x.AppId);
        foreach (StoreGame game in library.Info.Values)
        {
            games[game.AppId] = game;
        }
    }

    /// <summary>Gets how many suggestions of a group are described, those found by searching for tags aside.</summary>
    public int Cut => 300;

    /// <summary>Finds the suggestions of a trial's group, as before anything is described.</summary>
    /// <param name="trial">The trial.</param>
    /// <param name="weights">How much store tags count.</param>
    /// <param name="cancellation">Abandons the work.</param>
    /// <returns>The suggestions.</returns>
    public async Task<RecommendationResult> Find(SeedTrial trial, TagWeights weights, CancellationToken cancellation = default)
    {
        List<IGameEntry> appraised = library.Appraisals.Keys.Where(x => !trial.Hidden.Contains(x) && library.Info.ContainsKey(x)).Order().Select(library.Entry).ToList();
        List<IGameEntry> dismissed = library.Dismissals.Where(x => x.Value != Dismissal.Passed).Select(x => x.Key).Where(x => !trial.Hidden.Contains(x) && !library.Appraisals.ContainsKey(x)).Order().Select(library.Entry).ToList();
        List<IGameEntry> tracked = library.Tracking.Keys.Where(x => !trial.Hidden.Contains(x) && !library.Appraisals.ContainsKey(x)).Order().Select(library.Entry).ToList();
        RecommendationResult result = await Recommender(weights).Recommend(
            appraised,
            dismissed,
            tracked,
            new() { Groups = [new() { Added = trial.Added.Select(library.Entry).ToList() }] },
            library.State.Tree,
            saved,
            Excluded(trial),
            "US",
            cancellation: cancellation);
        foreach (Recommendation recommendation in result.Groups[0].Games)
        {
            games.TryAdd(recommendation.Game.AppId, recommendation.Game);
        }

        return result;
    }

    /// <summary>Gets how near the top the hidden games the user likes are in a list, from 0 to 1.</summary>
    /// <param name="trial">The trial.</param>
    /// <param name="listed">The games in order.</param>
    /// <returns>The mean over them, one not listed counting nothing.</returns>
    public double Gain(SeedTrial trial, IReadOnlyList<Recommendation> listed)
    {
        Dictionary<uint, int> places = Places(listed);
        return trial.Hidden.Where(IsLiked).Select(x => places.TryGetValue(x, out int place) ? 1 / (1 + ((place - 1) / half)) : 0).DefaultIfEmpty().Average();
    }

    /// <summary>Orders what a search found, once the games wanted of it are described.</summary>
    /// <param name="trial">The trial.</param>
    /// <param name="result">What the search found.</param>
    /// <param name="ranking">How much each thing counts.</param>
    /// <param name="cancellation">Abandons the work.</param>
    /// <returns>The games in order.</returns>
    public async Task<IReadOnlyList<Recommendation>> Order(SeedTrial trial, RecommendationResult result, RankingWeights ranking, CancellationToken cancellation = default)
    {
        Dictionary<uint, GameDescription> pool = Kept(trial);
        DescriptorSuggestions suggestions = Suggestions(trial, pool, ranking);
        await Fill(pool, suggestions.Wanted(result), cancellation);
        return await suggestions.Arrange(result, Excluded(trial), true, cancellation);
    }

    /// <summary>Runs a trial: the search, the ordering once the games are described and, if wanted, the looking further.</summary>
    /// <param name="trial">The trial.</param>
    /// <param name="tags">How much store tags count before description.</param>
    /// <param name="ranking">How much each thing counts after.</param>
    /// <param name="isWidening">Whether to look further from the best matches.</param>
    /// <param name="cancellation">Abandons the work.</param>
    /// <returns>What became of the hidden games.</returns>
    public async Task<SeedOutcome> Run(SeedTrial trial, TagWeights tags, RankingWeights ranking, bool isWidening, CancellationToken cancellation = default)
    {
        RecommendationResult result = await Find(trial, tags, cancellation);
        Dictionary<uint, GameDescription> pool = Kept(trial);
        DescriptorSuggestions suggestions = Suggestions(trial, pool, ranking);
        IReadOnlyList<uint> wanted = suggestions.Wanted(result);
        await Fill(pool, wanted, cancellation);
        IReadOnlyList<Recommendation> shared = await Shared(trial, result, ranking, cancellation);
        Func<uint, bool> isExcluded = Excluded(trial);
        IReadOnlyList<Recommendation> ordered = await suggestions.Arrange(result, isExcluded, true, cancellation);
        Dictionary<uint, int> places = Places(ordered);
        SeedOutcome outcome = new()
        {
            Trial = trial,
            TagPosition = Places(result.Groups[0].Games).GetValueOrDefault(trial.Target),
            IsDescribed = wanted.Contains(trial.Target),
            Position = places.GetValueOrDefault(trial.Target),
            TagGain = Gain(trial, result.Groups[0].Games),
            Gain = Gain(trial, ordered),
            SharedPosition = Places(shared).GetValueOrDefault(trial.Target),
            SharedGain = Gain(trial, shared),
            Accuracy = Accuracy(trial, places),
            Listed = ordered.Count
        };
        if (!isWidening)
        {
            return outcome;
        }

        RecommendationResult widened = await Widen(trial, result, tags, ranking, cancellation);
        IReadOnlyList<Recommendation> wider = await Order(trial, widened, ranking, cancellation);
        return outcome with
        {
            WidenedPosition = Places(wider).GetValueOrDefault(trial.Target),
            WidenedGain = Gain(trial, wider),
            Added = widened.Groups[0].Games.Count - result.Groups[0].Games.Count
        };
    }

    /// <summary>Looks further from the best matches of a search, as the app does once its games are described.</summary>
    /// <param name="trial">The trial.</param>
    /// <param name="result">What the search found.</param>
    /// <param name="tags">How much store tags count before description.</param>
    /// <param name="ranking">How much each thing counts after, which says which the best matches are.</param>
    /// <param name="cancellation">Abandons the work.</param>
    /// <returns>What the search found, with what looking further found.</returns>
    public async Task<RecommendationResult> Widen(SeedTrial trial, RecommendationResult result, TagWeights tags, RankingWeights ranking, CancellationToken cancellation = default)
    {
        Dictionary<uint, GameDescription> pool = Kept(trial);
        DescriptorSuggestions suggestions = Suggestions(trial, pool, ranking);
        await Fill(pool, suggestions.Wanted(result), cancellation);
        Func<uint, bool> isExcluded = Excluded(trial);
        IReadOnlyList<IReadOnlyList<Recommendation>> more = await Recommender(tags).Widen(
            result, await suggestions.Best(result, isExcluded, cancellation), isExcluded, "US", cancellation);
        foreach (Recommendation recommendation in more[0])
        {
            games.TryAdd(recommendation.Game.AppId, recommendation.Game);
        }

        return result with { Groups = [result.Groups[0] with { Games = [.. result.Groups[0].Games, .. more[0]] }] };
    }

    /// <summary>Gets the names of the first suggestions for some added games, once described and looked further.</summary>
    /// <param name="added">The added games.</param>
    /// <param name="count">How many names.</param>
    /// <param name="cancellation">Abandons the work.</param>
    /// <returns>The names before looking further and after.</returns>
    public async Task<(IReadOnlyList<string> First, IReadOnlyList<string> Widened)> List(IReadOnlyList<uint> added, int count, CancellationToken cancellation = default)
    {
        SeedTrial trial = Untouched(added);
        RecommendationResult result = await Find(trial, new(), cancellation);
        IReadOnlyList<Recommendation> first = await Order(trial, result, new(), cancellation);
        IReadOnlyList<Recommendation> wider = await Order(trial, await Widen(trial, result, new(), new(), cancellation), new(), cancellation);
        return (first.Take(count).Select(x => x.Game.Name).ToList(), wider.Take(count).Select(x => x.Game.Name).ToList());
    }

    /// <summary>Gets the trial of some added games with nothing hidden, which is a search as the app would make it.</summary>
    /// <param name="added">The added games.</param>
    /// <returns>The trial.</returns>
    public SeedTrial Untouched(IReadOnlyList<uint> added)
        => new() { Kind = "Listed", Group = 0, Added = added, Target = 0, Hidden = new HashSet<uint>() };

    // The order as it was when three groups shared one group's cut, which needs nothing described beyond this group's.
    private async Task<IReadOnlyList<Recommendation>> Shared(SeedTrial trial, RecommendationResult result, RankingWeights ranking, CancellationToken cancellation = default)
    {
        IReadOnlyList<Recommendation> found = result.Groups[0].Games;
        List<uint> wanted = result.Seeds
            .Concat(found.Where(x => !x.IsFromSearch).Take(Cut / 3).Concat(found.Where(x => x.IsFromSearch).Take(33)).Select(x => x.Game.AppId))
            .ToList();
        Dictionary<uint, GameDescription> pool = Kept(trial);
        DescriptorSuggestions suggestions = Suggestions(trial, pool, ranking);
        await Fill(pool, wanted, cancellation);
        return await suggestions.Arrange(result, Excluded(trial), true, cancellation);
    }

    // What the account already has described, of the games nothing need be hidden of.
    private Dictionary<uint, GameDescription> Kept(SeedTrial trial)
        => saved.Where(x => !trial.Hidden.Contains(x.Key)).ToDictionary();

    private Recommender Recommender(TagWeights weights)
    {
        // Down the middle, so that chance moves no score and runs can be compared.
        Mock<Random> chance = new();
        chance.Setup(x => x.NextDouble()).Returns(0.5);
        return new(store, cache, chance.Object, weights);
    }

    private DescriptorSuggestions Suggestions(SeedTrial trial, Dictionary<uint, GameDescription> pool, RankingWeights weights)
    {
        Mock<IDescriptorService> descriptors = new();
        descriptors.SetupGet(x => x.IsOpen).Returns(true);
        descriptors.SetupGet(x => x.Tree).Returns(library.State.Tree);
        descriptors.SetupGet(x => x.Descriptions).Returns(pool);
        descriptors.SetupGet(x => x.Notes).Returns(library.State.Notes.Where(x => !trial.Hidden.Contains(x.AppId)).ToList());
        descriptors.SetupGet(x => x.SetScores).Returns(library.State.SetScores);
        descriptors.Setup(x => x.Listings(It.IsAny<IReadOnlyList<uint>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((IReadOnlyList<uint> ids, CancellationToken _) => ids.Where(games.ContainsKey).Select(x => games[x]).ToList());
        return new(descriptors.Object, new DescriptorRanker(weights), new ReviewReception());
    }

    // A game has a description in a trial only if the app would have one: kept for the account, or wanted by this search.
    private async Task Fill(Dictionary<uint, GameDescription> pool, IReadOnlyList<uint> wanted, CancellationToken cancellation = default)
    {
        await describe(wanted.Where(x => !saved.ContainsKey(x)).ToList(), cancellation);
        foreach (uint appId in wanted)
        {
            if ((saved.GetValueOrDefault(appId) ?? cache.Descriptions.GetValueOrDefault(appId)) is GameDescription description)
            {
                pool[appId] = description;
            }
        }
    }

    private Func<uint, bool> Excluded(SeedTrial trial)
        => x => !trial.Hidden.Contains(x)
            && (library.Appraisals.ContainsKey(x) || library.Dismissals.ContainsKey(x) || library.Tracking.ContainsKey(x) || library.Ignored.Contains(x));

    private Dictionary<uint, int> Places(IReadOnlyList<Recommendation> listed)
        => listed.Select((x, i) => (x.Game.AppId, Place: i + 1)).ToDictionary(x => x.AppId, x => x.Place);

    private bool IsLiked(uint appId)
        => library.Appraisals.TryGetValue(appId, out Appraisal appraisal) && appraisal >= Appraisal.Like;

    private double Accuracy(SeedTrial trial, Dictionary<uint, int> places)
    {
        List<uint> listed = trial.Hidden.Where(places.ContainsKey).ToList();
        return accuracy.Measure(
            listed.Where(IsLiked).Select(x => -(double)places[x]).ToList(),
            listed.Where(x => !IsLiked(x)).Select(x => -(double)places[x]).ToList());
    }
}
