namespace Markwardt.SteamCurator;

/// <summary>Orders the suggestions of the seed groups by their descriptors, and tells which games must be described for that.</summary>
internal interface IDescriptorSuggestions
{
    /// <summary>Gets the games that are to be described for some suggestions: their seeds and the foremost each group suggested.</summary>
    /// <param name="result">The suggestions.</param>
    /// <returns>The games, the seeds first.</returns>
    IReadOnlyList<uint> Wanted(RecommendationResult result);

    /// <summary>
    /// Orders what each group suggested by how well the descriptors match its seeds, adds the described games that fit it as
    /// well as the better half of those, and lets the groups take turns.
    /// </summary>
    /// <param name="result">The suggestions.</param>
    /// <param name="isExcluded">Tells which games must not be suggested.</param>
    /// <param name="isSettled">
    /// Whether nothing is left to be described, so that a game that has not been goes below those that have. While games are
    /// still to be described, it keeps its place.
    /// </param>
    /// <param name="cancellation">Abandons the work.</param>
    /// <returns>The suggestions in order, each game once.</returns>
    Task<IReadOnlyList<Recommendation>> Arrange(RecommendationResult result, Func<uint, bool> isExcluded, bool isSettled, CancellationToken cancellation = default);

    /// <summary>Gets the described games that match each group best, from which more can be looked for.</summary>
    /// <param name="result">The suggestions.</param>
    /// <param name="isExcluded">Tells which games must not be suggested.</param>
    /// <param name="cancellation">Abandons the work.</param>
    /// <returns>The games group by group, none for a group that nothing described says what it is after.</returns>
    Task<IReadOnlyList<IReadOnlyList<uint>>> Best(RecommendationResult result, Func<uint, bool> isExcluded, CancellationToken cancellation = default);

    /// <summary>Lets the groups take turns with what they suggested, in the order they suggested it.</summary>
    /// <param name="result">The suggestions.</param>
    /// <returns>The suggestions that pass the descriptor filters, each game once.</returns>
    IReadOnlyList<Recommendation> Interleave(RecommendationResult result);
}

/// <inheritdoc />
/// <param name="descriptors">Knows what games are like.</param>
/// <param name="ranker">Scores them.</param>
/// <param name="reception">What a game's reviews do to its score.</param>
internal sealed class DescriptorSuggestions(IDescriptorService descriptors, IDescriptorRanker ranker, IReviewReception reception) : IDescriptorSuggestions
{
    // How many suggestions of each group are described, how many more of those found by searching for tags, which would
    // otherwise be too far down to be, and how many of those found by looking further from its best matches.
    private readonly int described = 300;
    private readonly int searched = 100;
    private readonly int widened = 100;

    // How many of a group's best matches are looked further from.
    private readonly int matches = 5;

    // The most games a group adds by their descriptors when it has none suggested to measure them against.
    private readonly int unmeasuredLimit = 20;

    /// <inheritdoc />
    public IReadOnlyList<uint> Wanted(RecommendationResult result)
    {
        List<List<Recommendation>> wanted = result.Groups
            .Select(x => x.Games.Where(y => !y.IsFromSearch && !y.IsFromMatches).Take(described)
                .Concat(x.Games.Where(y => y.IsFromSearch).Take(searched))
                .Concat(x.Games.Where(y => y.IsFromMatches).Take(widened))
                .ToList())
            .ToList();
        return result.Seeds
            .Concat(result.Groups.SelectMany(x => x.Rejected).Select(x => x.AppId))
            .Concat(TakeTurns(wanted).Select(x => x.Game.AppId))
            .Distinct()
            .ToList();
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<Recommendation>> Arrange(RecommendationResult result, Func<uint, bool> isExcluded, bool isSettled, CancellationToken cancellation = default)
    {
        if (!descriptors.IsOpen)
        {
            return Interleave(result);
        }

        return TakeTurns(await OrderGroups(result, isExcluded, isSettled, cancellation));
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<IReadOnlyList<uint>>> Best(RecommendationResult result, Func<uint, bool> isExcluded, CancellationToken cancellation = default)
    {
        if (!descriptors.IsOpen)
        {
            return [.. result.Groups.Select(_ => Array.Empty<uint>())];
        }

        List<IReadOnlyList<Recommendation>> ordered = await OrderGroups(result, isExcluded, true, cancellation);
        return ordered
            .Zip(result.Groups, (games, group) => (IReadOnlyList<uint>)(IsJudged(group)
                ? games.Where(x => descriptors.Descriptions.GetValueOrDefault(x.Game.AppId) is { Ratings.Count: > 0 }).Take(matches).Select(x => x.Game.AppId).ToList()
                : []))
            .ToList();
    }

    // Each group in its own order, before they take turns.
    private async Task<List<IReadOnlyList<Recommendation>>> OrderGroups(RecommendationResult result, Func<uint, bool> isExcluded, bool isSettled, CancellationToken cancellation = default)
    {
        HashSet<uint> seeds = [.. result.Seeds, .. Rejected(result)];
        List<uint> others = descriptors.Descriptions
            .Where(x => x.Value.Ratings.Count > 0 && !seeds.Contains(x.Key) && !result.Appraisals.ContainsKey(x.Key) && !isExcluded(x.Key))
            .Select(x => x.Key)
            .ToList();
        List<StoreGame> listings = result.Groups.Any(x => x.Seeds.Count > 0)
            ? (await descriptors.Listings(others, cancellation)).Where(x => !x.IsComingSoon).ToList()
            : [];
        DateOnly today = DateOnly.FromDateTime(DateTime.Now);
        Dictionary<uint, double> neighbors = [];
        HashSet<uint> rejected = Rejected(result);
        return result.Groups.Select(x => (IReadOnlyList<Recommendation>)Filter(x, Order(x, result.Appraisals, listings, today, isSettled, neighbors), rejected)).ToList();
    }

    /// <inheritdoc />
    public IReadOnlyList<Recommendation> Interleave(RecommendationResult result)
    {
        HashSet<uint> rejected = Rejected(result);
        return TakeTurns(result.Groups.Select(x => Filter(x, x.Games, rejected)));
    }

    private List<Recommendation> Order(
        GroupResult group, IReadOnlyDictionary<uint, Appraisal> appraisals, List<StoreGame> listings, DateOnly today, bool isSettled, Dictionary<uint, double> neighbors)
    {
        // The games the user added say what the group is after. Those drawn only widen where its suggestions come from, so that
        // they cannot outvote the added ones. A group none of whose measure has been described has nothing to judge other games by.
        IReadOnlyList<uint> measured = Measured(group);
        bool isJudged = IsJudged(group);
        HashSet<uint> suggested = [.. group.Games.Select(x => x.Game.AppId)];
        List<Recommendation> found = isJudged
            ? listings.Where(x => !suggested.Contains(x.AppId) && group.Filter.Passes(x, today))
                .Select(x => new Recommendation { Game = x, SimilarTo = [], IsFromDescriptors = true })
                .ToList()
            : [];
        // A game found only so counts as the least similar of those Steam gave, and so is judged by how it matches. Where it
        // would have stood before description is not known, so it is taken to have stood in the middle.
        double least = group.Games.Select(x => x.Merit).DefaultIfEmpty().Min();
        List<double> standing = group.Games.Where(x => !x.IsFromMatches).Select(x => x.Score).Order().ToList();
        double middle = standing.Count == 0 ? 0 : standing[(standing.Count - 1) / 2];
        found = found.Select(x => x with { Merit = least, Score = middle }).ToList();
        List<Recommendation> candidates = [.. group.Games, .. found];
        if (candidates.Count == 0)
        {
            return candidates;
        }

        IReadOnlyDictionary<uint, double> scores = ranker.Score(new()
        {
            Tree = descriptors.Tree,
            Descriptions = descriptors.Descriptions,
            Seeds = measured,
            SeedTags = group.Seeds.Zip(group.SeedTags).Where(x => measured.Contains(x.First)).Select(x => x.Second).ToList(),
            Appraisals = appraisals,
            Notes = descriptors.Notes.ToList(),
            Rejected = group.Rejected.Select(x => x.AppId).ToList(),
            Favored = group.Favored,
            IsAdultWelcome = group.Filter.IncludedTraits.HasFlag(GameTraits.Adult)
                || group.Seeds.Zip(group.SeedTraits).Any(x => measured.Contains(x.First) && x.Second.HasFlag(GameTraits.Adult)),
            SetScores = descriptors.SetScores,
            Neighbors = neighbors,
            Candidates = candidates
                .Select(x => new RankingCandidate(x.Game.AppId, x.Merit, reception.Factor(x.Game)) { Tags = x.Game.TagIds, IsAdult = x.Game.Traits.HasFlag(GameTraits.Adult), Prior = x.Score })
                .ToList()
        });
        if (scores.Count == 0)
        {
            return [.. group.Games];
        }

        List<Recommendation> placed = group.Games.Where(x => scores.ContainsKey(x.Game.AppId)).OrderByDescending(x => scores[x.Game.AppId]).ToList();
        double bar = placed.Count == 0 ? 0 : scores[placed[(placed.Count - 1) / 2].Game.AppId];
        IEnumerable<Recommendation> added = found.Where(x => scores.GetValueOrDefault(x.Game.AppId) >= bar && scores.ContainsKey(x.Game.AppId))
            .OrderByDescending(x => scores[x.Game.AppId])
            .Take(placed.Count == 0 ? unmeasuredLimit : found.Count);
        Queue<Recommendation> turns = new(placed.Concat(added).OrderByDescending(x => scores[x.Game.AppId]));
        if (isSettled)
        {
            return [.. turns, .. group.Games.Where(x => !scores.ContainsKey(x.Game.AppId))];
        }

        List<Recommendation> arranged = group.Games.Select(x => scores.ContainsKey(x.Game.AppId) ? turns.Dequeue() : x).ToList();
        arranged.AddRange(turns);
        return arranged;
    }

    private IReadOnlyList<uint> Measured(GroupResult group)
        => group.Added.Count > 0 ? group.Added : group.Seeds;

    private bool IsJudged(GroupResult group)
        => (group.Favored.Count > 0 && group.Seeds.Count > 0) || Measured(group).Any(x => descriptors.Descriptions.GetValueOrDefault(x) is { Ratings.Count: > 0 });

    private List<Recommendation> Filter(GroupResult group, IReadOnlyList<Recommendation> games, HashSet<uint> rejected)
        => games.Where(x => !rejected.Contains(x.Game.AppId) && group.Filter.MatchesDescriptors(descriptors.Descriptions.GetValueOrDefault(x.Game.AppId) is GameDescription description ? descriptors.Tree.Present(description) : []))
            .ToList();

    // A game one group was told to be less like is not listed by another either.
    private HashSet<uint> Rejected(RecommendationResult result)
        => [.. result.Groups.SelectMany(x => x.Rejected).Select(x => x.AppId)];

    // One from each group in turn. A group whose next game is listed already gives the one after, and a group that runs out
    // drops from the turns.
    private List<Recommendation> TakeTurns(IEnumerable<IReadOnlyList<Recommendation>> groups)
    {
        List<Queue<Recommendation>> queues = groups.Select(x => new Queue<Recommendation>(x)).ToList();
        HashSet<uint> listed = [];
        List<Recommendation> turns = [];
        while (queues.Any(x => x.Count > 0))
        {
            for (int group = 0; group < queues.Count; group++)
            {
                while (queues[group].TryDequeue(out Recommendation? next))
                {
                    if (listed.Add(next.Game.AppId))
                    {
                        turns.Add(next with { Group = group });
                        break;
                    }
                }
            }
        }

        return turns;
    }
}
