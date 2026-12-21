namespace Markwardt.SteamCurator;

/// <summary>What the user's appraised, dismissed and tracked games say about the tags they like and dislike.</summary>
internal interface ITasteProfile
{
    /// <summary>Tells how far a game's tags lean toward what the user likes.</summary>
    /// <param name="tags">The game's tag ids, most relevant first.</param>
    /// <returns>A share from zero, no lean toward it, to one, the strongest.</returns>
    double Affinity(IReadOnlyList<int> tags);

    /// <summary>Tells how far a game's tags lean toward what the user dislikes or dismissed.</summary>
    /// <param name="tags">The game's tag ids, most relevant first.</param>
    /// <returns>A share from zero, no lean away from it, to one, the strongest.</returns>
    double Aversion(IReadOnlyList<int> tags);

    /// <summary>Tells how much two games' tags are alike.</summary>
    /// <param name="first">The tag ids of one game, most relevant first.</param>
    /// <param name="second">The tag ids of the other, most relevant first.</param>
    /// <returns>A share from zero, nothing alike, to one, the same.</returns>
    double Likeness(IReadOnlyList<int> first, IReadOnlyList<int> second);

    /// <summary>Gets the tags that set the games the user likes apart, the most telling first.</summary>
    /// <param name="count">The most to give.</param>
    /// <returns>The tag ids, of tags that at least two liked games have, and of those the user pinned as liked.</returns>
    IReadOnlyList<int> Favorites(int count);

    /// <summary>Gets the tags the user's games lean most toward liking or disliking.</summary>
    /// <param name="isLiked">Whether to give the liked tags or the disliked.</param>
    /// <param name="count">The most to give.</param>
    /// <returns>The tags with how strongly they lean, the strongest first.</returns>
    IReadOnlyList<TagLean> Strongest(bool isLiked, int count);
}

/// <inheritdoc cref="ITasteProfile" />
internal sealed class TasteProfile : ITasteProfile
{
    // How many of a game's foremost tags count toward comparing games, and how fast the weight of a tag falls with its place.
    private readonly int tagsConsidered = 20;
    private readonly double fall = 0.15;

    // The same for what a game's tags lean toward. A game's first tags say most of what it is, and the more a game is read by, the more
    // its leaning is the average of tags that are in everything.
    private readonly int leanTags = 5;
    private readonly double leanFall = 0.4;

    // How many games' worth of nothing a tag's lean is drawn toward, so that one game says little, and how far a game's leaning counts.
    private readonly double shrinkage = 3;
    private readonly double leanScale = 4;

    // What a tag the user pinned leans, as strongly as the strongest tags learned, and how many games a tag must be in to be listed.
    private readonly double pinnedLean = 0.3;
    private readonly double slightLean = 0.1;
    private readonly int listedAppearances = 2;

    // How much each kind of verdict counts for or against.
    private readonly (Appraisal Appraisal, double Weight)[] likes = [(Appraisal.Favorite, 3), (Appraisal.Love, 2), (Appraisal.Like, 1)];
    private readonly (Appraisal Appraisal, double Weight)[] dislikes = [(Appraisal.Dislike, 1), (Appraisal.Hate, 2)];
    private readonly double dismissalWeight = 0.5;
    private readonly double expulsionWeight = 1.5;

    // Tracking leans a profile the way an appraisal does: a priority as a Love, a tracked game as a Like and a backburner game only a little.
    private readonly (Tracking Tracking, double Weight, bool IsEvidence)[] trackings = [(Tracking.Priority, 2, true), (Tracking.Tracked, 1, true), (Tracking.Backburner, 0.1, false)];
    private readonly Dictionary<int, double> idf = [];
    private readonly Dictionary<int, double> leans = [];
    private readonly Dictionary<int, int> appearances = [];
    private readonly Dictionary<int, int> support = [];
    private readonly Dictionary<int, double> likedWeight = [];
    private readonly Dictionary<int, bool> pins;
    private readonly double unseenWeight;

    /// <summary>Initializes a new instance of the <see cref="TasteProfile"/> class.</summary>
    /// <param name="appraised">The appraised games, with the store's information where it is known.</param>
    /// <param name="dismissed">The games dismissed without an appraisal, with the store's information where it is known.</param>
    /// <param name="tracked">The games tracked without an appraisal, with the store's information where it is known.</param>
    /// <param name="pinned">Tags the user chose to like, true, or dislike, false, whatever their games say.</param>
    public TasteProfile(IEnumerable<IGameEntry> appraised, IEnumerable<IGameEntry> dismissed, IEnumerable<IGameEntry>? tracked = null, IReadOnlyDictionary<int, bool>? pinned = null)
    {
        pins = pinned is null ? [] : new(pinned);
        List<Verdict> verdicts = [];
        foreach (IGameEntry entry in appraised)
        {
            if (entry.Info is { TagIds.Count: > 0 } info && entry.Appraisal is Appraisal appraisal)
            {
                (Appraisal Appraisal, double Weight) like = likes.FirstOrDefault(x => x.Appraisal == appraisal);
                (Appraisal Appraisal, double Weight) dislike = dislikes.FirstOrDefault(x => x.Appraisal == appraisal);
                if (like.Weight > 0)
                {
                    verdicts.Add(new(info.TagIds, like.Weight, true, false));
                }
                else if (dislike.Weight > 0)
                {
                    verdicts.Add(new(info.TagIds, -dislike.Weight, true, false));
                }
            }
        }

        verdicts.AddRange(dismissed.Where(x => x.Info is { TagIds.Count: > 0 }).Select(x => new Verdict(x.Info!.TagIds, -(x.IsExpelled ? expulsionWeight : dismissalWeight), true, false)));

        // An appraisal says more than tracking, so a game with one counts only by it.
        foreach (IGameEntry entry in (tracked ?? []).Where(x => x.Appraisal is null && x.Info is { TagIds.Count: > 0 }))
        {
            (Tracking Tracking, double Weight, bool IsEvidence) level = trackings.FirstOrDefault(x => x.Tracking == entry.Tracking);
            if (level.Weight > 0)
            {
                verdicts.Add(new(entry.Info!.TagIds, level.Weight, level.IsEvidence, !level.IsEvidence));
            }
        }

        Dictionary<int, int> frequency = [];
        foreach (Verdict verdict in verdicts)
        {
            foreach (int tag in verdict.Tags.Take(tagsConsidered).Distinct())
            {
                frequency[tag] = frequency.GetValueOrDefault(tag) + 1;
            }
        }

        foreach ((int tag, int games) in frequency)
        {
            idf[tag] = Math.Log(1 + (verdicts.Count / (1.0 + games)));
        }

        unseenWeight = Math.Log(1 + verdicts.Count);
        foreach (Verdict verdict in verdicts.Where(x => x.Value > 0 && x.IsEvidence))
        {
            foreach (int tag in verdict.Tags.Take(tagsConsidered).Distinct())
            {
                support[tag] = support.GetValueOrDefault(tag) + 1;
                likedWeight[tag] = likedWeight.GetValueOrDefault(tag) + verdict.Value;
            }
        }

        // A tag leans by how far the games it is in were thought of above or below the average game, so that what is in everything the
        // user plays says nothing, and the same holds for a user who has so far only said what they like. A backburner game is no
        // opinion of the user's to average, only a slight lean toward its tags.
        List<Verdict> opinions = [.. verdicts.Where(x => !x.IsSlight)];
        if (verdicts.Count > 0)
        {
            double average = opinions.Count == 0 ? 0 : opinions.Average(x => x.Value);
            Dictionary<int, double> deviation = [];
            Dictionary<int, double> exposure = [];
            foreach (Verdict verdict in verdicts)
            {
                double distance = verdict.IsSlight ? slightLean : verdict.Value - average;
                foreach ((int tag, double share) in Shares(verdict.Tags))
                {
                    deviation[tag] = deviation.GetValueOrDefault(tag) + (distance * share);
                    exposure[tag] = exposure.GetValueOrDefault(tag) + share;
                    appearances[tag] = appearances.GetValueOrDefault(tag) + 1;
                }
            }

            foreach ((int tag, double distance) in deviation)
            {
                leans[tag] = distance / (exposure[tag] + shrinkage);
            }
        }

        foreach ((int tag, bool isLiked) in pins)
        {
            leans[tag] = isLiked ? pinnedLean : -pinnedLean;
        }
    }

    /// <inheritdoc />
    public double Affinity(IReadOnlyList<int> tags)
        => Math.Clamp(Lean(tags) * leanScale, 0, 1);

    /// <inheritdoc />
    public double Aversion(IReadOnlyList<int> tags)
        => Math.Clamp(-Lean(tags) * leanScale, 0, 1);

    /// <inheritdoc />
    public double Likeness(IReadOnlyList<int> first, IReadOnlyList<int> second)
    {
        Dictionary<int, double> other = Vector(second);
        return Cosine(Vector(first), other);
    }

    /// <inheritdoc />
    public IReadOnlyList<int> Favorites(int count)
        => pins.Where(x => x.Value).Select(x => x.Key).Order()
            .Concat(support.Where(x => x.Value >= 2 && !pins.ContainsKey(x.Key))
                .OrderByDescending(x => Math.Round(leans.GetValueOrDefault(x.Key), 6))
                .ThenByDescending(x => likedWeight.GetValueOrDefault(x.Key))
                .ThenBy(x => x.Key)
                .Select(x => x.Key))
            .Take(count)
            .ToList();

    /// <inheritdoc />
    public IReadOnlyList<TagLean> Strongest(bool isLiked, int count)
        => leans.Where(x => isLiked ? x.Value > 0 : x.Value < 0)
            .Where(x => pins.ContainsKey(x.Key) || appearances.GetValueOrDefault(x.Key) >= listedAppearances)
            .OrderByDescending(x => Math.Abs(x.Value))
            .ThenBy(x => x.Key)
            .Take(count)
            .Select(x => new TagLean { TagId = x.Key, Weight = x.Value, IsPinned = pins.ContainsKey(x.Key) })
            .ToList();

    // How far a game's foremost tags lean, in all, toward what the user likes if above zero and away from it if below.
    private double Lean(IReadOnlyList<int> tags)
        => Shares(tags).Sum(x => x.Share * leans.GetValueOrDefault(x.Tag));

    // The foremost tags of a game, each with its share of the whole, which together make one.
    private List<(int Tag, double Share)> Shares(IReadOnlyList<int> tags)
    {
        List<(int Tag, double Share)> shares = [];
        foreach (int tag in tags.Take(leanTags).Distinct())
        {
            shares.Add((tag, 1 / (1 + (leanFall * shares.Count))));
        }

        double total = shares.Sum(x => x.Share);
        return [.. shares.Select(x => (x.Tag, x.Share / total))];
    }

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

    private sealed record Verdict(IReadOnlyList<int> Tags, double Value, bool IsEvidence, bool IsSlight);
}
