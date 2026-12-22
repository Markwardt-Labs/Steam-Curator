namespace Markwardt.SteamCurator;

/// <summary>Orders suggestions by their descriptors, and tells which games must be described for that.</summary>
internal interface IDescriptorSuggestions
{
    /// <summary>Gets the games that are to be described for some suggestions: their seeds and the foremost suggested.</summary>
    /// <param name="result">The suggestions.</param>
    /// <returns>The games, the seeds first.</returns>
    IReadOnlyList<uint> Wanted(RecommendationResult result);

    /// <summary>
    /// Orders the suggestions by how well their descriptors match. A game that has not been described keeps its place, and the
    /// described ones are ordered among the places they held. Described games that were not suggested, but match as well as
    /// the best of those that were, are added.
    /// </summary>
    /// <param name="result">The suggestions.</param>
    /// <param name="passes">Tells whether a game passes the filters and may be suggested.</param>
    /// <param name="cancellation">Abandons the work.</param>
    /// <returns>The suggestions in order, which are those given if there is nothing to order them by.</returns>
    Task<IReadOnlyList<Recommendation>> Arrange(RecommendationResult result, Func<StoreGame, bool> passes, CancellationToken cancellation = default);
}

/// <inheritdoc />
/// <param name="descriptors">Knows what games are like.</param>
/// <param name="ranker">Scores them.</param>
/// <param name="reception">What a game's reviews do to its score.</param>
internal sealed class DescriptorSuggestions(IDescriptorService descriptors, IDescriptorRanker ranker, IReviewReception reception) : IDescriptorSuggestions
{
    private readonly int described = 300;

    // The most games added that were not suggested, and how good one must be: as good as this place among those that were.
    private readonly int foundLimit = 20;
    private readonly int foundBar = 10;

    /// <inheritdoc />
    public IReadOnlyList<uint> Wanted(RecommendationResult result)
        => result.Seeds.Concat(result.Games.Take(described).Select(x => x.Game.AppId)).Distinct().ToList();

    /// <inheritdoc />
    public async Task<IReadOnlyList<Recommendation>> Arrange(RecommendationResult result, Func<StoreGame, bool> passes, CancellationToken cancellation = default)
    {
        if (!descriptors.IsOpen || result.Games.Count == 0)
        {
            return result.Games;
        }

        HashSet<uint> suggested = [.. result.Games.Select(x => x.Game.AppId), .. result.Seeds];
        List<uint> others = descriptors.Descriptions.Where(x => !suggested.Contains(x.Key) && x.Value.Ratings.Count > 0).Select(x => x.Key).ToList();
        List<StoreGame> found = (await descriptors.Listings(others, cancellation)).Where(x => !x.IsComingSoon && passes(x)).ToList();

        Dictionary<uint, Recommendation> suggestions = result.Games.DistinctBy(x => x.Game.AppId).ToDictionary(x => x.Game.AppId);
        foreach (StoreGame game in found)
        {
            suggestions.TryAdd(game.AppId, new() { Game = game, SimilarTo = [], IsFromDescriptors = true });
        }

        IReadOnlyDictionary<uint, double> scores = ranker.Score(new()
        {
            Tree = descriptors.Tree,
            Descriptions = descriptors.Descriptions,
            Seeds = result.Seeds,
            SeedTags = result.SeedTags,
            Appraisals = result.Appraisals,
            Notes = descriptors.Notes.ToList(),
            SetScores = descriptors.SetScores,
            Candidates = suggestions.Values.Select(x =>
            {
                double factor = reception.Factor(x.Game);
                return new RankingCandidate(x.Game.AppId, x.Score / factor, factor) { Tags = x.Game.TagIds };
            }).ToList()
        });
        if (scores.Count == 0)
        {
            return result.Games;
        }

        List<Recommendation> placed = result.Games.Where(x => scores.ContainsKey(x.Game.AppId)).OrderByDescending(x => scores[x.Game.AppId]).ToList();
        double bar = placed.Count == 0 ? double.MaxValue : scores[placed[Math.Min(foundBar, placed.Count) - 1].Game.AppId];
        IEnumerable<Recommendation> added = found.Select(x => x.AppId)
            .Where(x => scores.GetValueOrDefault(x) > bar)
            .OrderByDescending(x => scores[x])
            .Take(foundLimit)
            .Select(x => suggestions[x]);
        Queue<Recommendation> turns = new(placed.Concat(added).OrderByDescending(x => scores[x.Game.AppId]));
        List<Recommendation> arranged = result.Games.Select(x => scores.ContainsKey(x.Game.AppId) ? turns.Dequeue() : x).ToList();
        arranged.AddRange(turns);
        return arranged;
    }
}
