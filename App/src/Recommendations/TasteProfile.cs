namespace Markwardt.SteamCurator;

/// <summary>What the user's appraised, dismissed and tracked games say about the tags they like and dislike.</summary>
internal interface ITasteProfile
{
    /// <summary>Tells how much a game's tags are like those of the games the user likes.</summary>
    /// <param name="tags">The game's tag ids, most relevant first.</param>
    /// <returns>A share from zero, nothing alike, to one, the same.</returns>
    double Affinity(IReadOnlyList<int> tags);

    /// <summary>Tells how much a game's tags are like those of the games the user dislikes or dismissed.</summary>
    /// <param name="tags">The game's tag ids, most relevant first.</param>
    /// <returns>A share from zero, nothing alike, to one, the same.</returns>
    double Aversion(IReadOnlyList<int> tags);

    /// <summary>Tells how much two games' tags are alike.</summary>
    /// <param name="first">The tag ids of one game, most relevant first.</param>
    /// <param name="second">The tag ids of the other, most relevant first.</param>
    /// <returns>A share from zero, nothing alike, to one, the same.</returns>
    double Likeness(IReadOnlyList<int> first, IReadOnlyList<int> second);

    /// <summary>Gets the tags that set the games the user likes apart, the most telling first.</summary>
    /// <param name="count">The most to give.</param>
    /// <returns>The tag ids, of tags that at least two liked games have.</returns>
    IReadOnlyList<int> Favorites(int count);
}

/// <inheritdoc cref="ITasteProfile" />
internal sealed class TasteProfile : ITasteProfile
{
    // How many of a game's foremost tags count, and how fast the weight of a tag falls with its place.
    private readonly int tagsConsidered = 20;
    private readonly double fall = 0.15;

    // How much each kind of verdict counts for or against.
    private readonly (Appraisal Appraisal, double Weight)[] likes = [(Appraisal.Favorite, 3), (Appraisal.Love, 2), (Appraisal.Like, 1)];
    private readonly (Appraisal Appraisal, double Weight)[] dislikes = [(Appraisal.Dislike, 1), (Appraisal.Hate, 2)];
    private readonly double dismissalWeight = 0.5;

    // Tracking leans a profile the way an appraisal does: a priority as a Love, a tracked game as a Like and a backburner game only a little.
    private readonly (Tracking Tracking, double Weight, bool IsEvidence)[] trackings = [(Tracking.Priority, 2, true), (Tracking.Tracked, 1, true), (Tracking.Backburner, 0.1, false)];
    private readonly Dictionary<int, double> idf = [];
    private readonly Dictionary<int, double> liked = [];
    private readonly Dictionary<int, double> disliked = [];
    private readonly Dictionary<int, int> support = [];
    private readonly double likedNorm;
    private readonly double dislikedNorm;
    private readonly double unseenWeight;

    /// <summary>Initializes a new instance of the <see cref="TasteProfile"/> class.</summary>
    /// <param name="appraised">The appraised games, with the store's information where it is known.</param>
    /// <param name="dismissed">The games dismissed without an appraisal, with the store's information where it is known.</param>
    /// <param name="tracked">The games tracked without an appraisal, with the store's information where it is known.</param>
    public TasteProfile(IEnumerable<IGameEntry> appraised, IEnumerable<IGameEntry> dismissed, IEnumerable<IGameEntry>? tracked = null)
    {
        List<(IReadOnlyList<int> Tags, double Weight, bool IsLiked, bool IsEvidence)> verdicts = [];
        foreach (IGameEntry entry in appraised)
        {
            if (entry.Info is { TagIds.Count: > 0 } info && entry.Appraisal is Appraisal appraisal)
            {
                (Appraisal Appraisal, double Weight) like = likes.FirstOrDefault(x => x.Appraisal == appraisal);
                (Appraisal Appraisal, double Weight) dislike = dislikes.FirstOrDefault(x => x.Appraisal == appraisal);
                if (like.Weight > 0)
                {
                    verdicts.Add((info.TagIds, like.Weight, true, true));
                }
                else if (dislike.Weight > 0)
                {
                    verdicts.Add((info.TagIds, dislike.Weight, false, true));
                }
            }
        }

        verdicts.AddRange(dismissed.Where(x => x.Info is { TagIds.Count: > 0 }).Select(x => (x.Info!.TagIds, dismissalWeight, false, true)));

        // An appraisal says more than tracking, so a game with one counts only by it.
        foreach (IGameEntry entry in (tracked ?? []).Where(x => x.Appraisal is null && x.Info is { TagIds.Count: > 0 }))
        {
            (Tracking Tracking, double Weight, bool IsEvidence) level = trackings.FirstOrDefault(x => x.Tracking == entry.Tracking);
            if (level.Weight > 0)
            {
                verdicts.Add((entry.Info!.TagIds, level.Weight, true, level.IsEvidence));
            }
        }

        Dictionary<int, int> frequency = [];
        foreach ((IReadOnlyList<int> tags, _, _, _) in verdicts)
        {
            foreach (int tag in tags.Take(tagsConsidered).Distinct())
            {
                frequency[tag] = frequency.GetValueOrDefault(tag) + 1;
            }
        }

        foreach ((int tag, int games) in frequency)
        {
            idf[tag] = Math.Log(1 + (verdicts.Count / (1.0 + games)));
        }

        unseenWeight = Math.Log(1 + verdicts.Count);
        foreach ((IReadOnlyList<int> tags, double weight, bool isLiked, bool isEvidence) in verdicts)
        {
            Dictionary<int, double> side = isLiked ? liked : disliked;
            foreach ((int tag, double share) in Vector(tags))
            {
                side[tag] = side.GetValueOrDefault(tag) + (weight * share);
                if (isLiked && isEvidence)
                {
                    support[tag] = support.GetValueOrDefault(tag) + 1;
                }
            }
        }

        likedNorm = Norm(liked);
        dislikedNorm = Norm(disliked);
    }

    /// <inheritdoc />
    public double Affinity(IReadOnlyList<int> tags)
        => Cosine(liked, likedNorm, Vector(tags));

    /// <inheritdoc />
    public double Aversion(IReadOnlyList<int> tags)
        => Cosine(disliked, dislikedNorm, Vector(tags));

    /// <inheritdoc />
    public double Likeness(IReadOnlyList<int> first, IReadOnlyList<int> second)
    {
        Dictionary<int, double> other = Vector(second);
        return Cosine(Vector(first), other);
    }

    /// <inheritdoc />
    public IReadOnlyList<int> Favorites(int count)
        => liked.Where(x => support.GetValueOrDefault(x.Key) >= 2)
            .OrderByDescending(x => x.Value)
            .ThenBy(x => x.Key)
            .Take(count)
            .Select(x => x.Key)
            .ToList();

    private Dictionary<int, double> Vector(IReadOnlyList<int> tags)
    {
        Dictionary<int, double> vector = [];
        for (int place = 0; place < Math.Min(tags.Count, tagsConsidered); place++)
        {
            int tag = tags[place];
            if (!vector.ContainsKey(tag))
            {
                vector[tag] = idf.GetValueOrDefault(tag, unseenWeight) / (1 + (fall * place));
            }
        }

        return vector;
    }

    private double Norm(Dictionary<int, double> vector)
        => Math.Sqrt(vector.Values.Sum(x => x * x));

    private double Cosine(Dictionary<int, double> profile, double profileNorm, Dictionary<int, double> game)
    {
        double norm = Norm(game);
        if (profileNorm == 0 || norm == 0)
        {
            return 0;
        }

        double dot = game.Sum(x => profile.TryGetValue(x.Key, out double weight) ? weight * x.Value : 0);
        return Math.Clamp(dot / (profileNorm * norm), 0, 1);
    }

    private double Cosine(Dictionary<int, double> first, Dictionary<int, double> second)
        => Cosine(first, Norm(first), second);
}
