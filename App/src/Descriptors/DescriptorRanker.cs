namespace Markwardt.SteamCurator;

/// <summary>Scores games by how well their descriptors match the seeds and the user's notes.</summary>
internal interface IDescriptorRanker
{
    /// <summary>Scores those of the games that have been described.</summary>
    /// <param name="input">What they are scored by.</param>
    /// <returns>Their scores, leaving out games nothing is known of. Empty if there is nothing to go by.</returns>
    IReadOnlyDictionary<uint, double> Score(RankingInput input);
}

/// <inheritdoc />
/// <param name="weights">How much each thing counts.</param>
internal sealed class DescriptorRanker(RankingWeights weights) : IDescriptorRanker
{
    // Keeps games with nothing in common with the seeds in the order they would have had among themselves.
    private readonly double floor = 0.01;

    // A common descriptor still says something.
    private readonly double rarityFloor = 0.3;

    // The strength from which a game counts as having a descriptor when its rarity is judged.
    private readonly double counted = 0.7;
    // The most the notes raise a game, or lower it, many times over.
    private readonly double mostNoteFactor = 20;

    // The most the notes speak of one descriptor, however many games say it.
    private readonly double mostPreference = 3;
    private readonly TagLikeness likeness = new();

    // How many of the appraised games most like a game speak for it, how many it takes to speak at all, and how much one must
    // be alike before what is said counts in full.
    private readonly int neighbors = 25;
    private readonly int leastAppraised = 20;
    private readonly double doubt = 0.3;
    private readonly double furthestTaste = 2;

    /// <summary>Initializes a new instance of the <see cref="DescriptorRanker"/> class with the weights found best.</summary>
    public DescriptorRanker()
        : this(new RankingWeights())
    {
    }

    /// <inheritdoc />
    public IReadOnlyDictionary<uint, double> Score(RankingInput input)
    {
        Dictionary<int, Descriptor> known = input.Tree.Descriptors.ToDictionary(x => x.Id);
        Dictionary<int, double> rarity = Rarity(input.Descriptions.Values, known);
        Dictionary<int, double> preference = Preference(input.Notes, input.Appraisals, known);

        // What the notes speak of counts for more when games are compared: what is liked is sought the harder and what is
        // disliked the less, while either tells appraised games apart.
        Dictionary<int, double> sought = Weigh(rarity, preference, x => x >= 0 ? 1 + (weights.NoteEmphasis * x) : 1 / (1 - (weights.NoteEmphasis * x)));
        Dictionary<int, double> telling = Weigh(rarity, preference, x => 1 + (weights.NoteEmphasis * Math.Abs(x)));
        Dictionary<uint, GameNote> notes = input.Notes.ToDictionary(x => x.AppId);
        List<Dictionary<int, double>> seeds = input.Seeds
            .Select(x => Seed(x, input, notes, known))
            .Where(x => x.Count > 0)
            .ToList();
        Dictionary<int, double> shared = seeds.SelectMany(x => x.Keys).Distinct()
            .ToDictionary(x => x, x => sought.GetValueOrDefault(x, rarityFloor) * Math.Pow(seeds.Average(seed => seed.GetValueOrDefault(x)), weights.SharedPower));

        List<(RankingCandidate Candidate, Dictionary<int, double> Has, double Shared, double Nearest)> described = [];
        foreach (RankingCandidate candidate in input.Candidates)
        {
            if (input.Descriptions.GetValueOrDefault(candidate.AppId) is GameDescription description && description.Ratings.Count > 0)
            {
                Dictionary<int, double> has = Has(description, known);
                described.Add((candidate, has, Covered(shared, has), Nearest(seeds, has, sought)));
            }
        }

        if (described.Count == 0 || (seeds.Count == 0 && preference.Count == 0))
        {
            return new Dictionary<uint, double>();
        }

        IReadOnlyList<double> alike = likeness.Measure(described.Select(x => x.Candidate.Tags).ToList(), input.SeedTags);
        Dictionary<uint, double> tagged = described.Zip(alike).DistinctBy(x => x.First.Candidate.AppId)
            .ToDictionary(x => x.First.Candidate.AppId, x => Math.Pow(weights.TagFloor + x.Second, weights.TagPower));
        Dictionary<uint, double> taste = Taste(described.Select(x => (x.Candidate.AppId, x.Has)).DistinctBy(x => x.AppId).ToList(), input, known, telling);
        double mostShared = Math.Max(described.Max(x => x.Shared), double.Epsilon);
        double mostNearest = Math.Max(described.Max(x => x.Nearest), double.Epsilon);
        double mostMerit = Math.Max(input.Candidates.Max(x => x.Merit), double.Epsilon);
        return described.DistinctBy(x => x.Candidate.AppId).ToDictionary(
            x => x.Candidate.AppId,
            x =>
            {
                double match = seeds.Count == 0 ? 1 : ((1 - weights.NearestShare) * x.Shared / mostShared) + (weights.NearestShare * x.Nearest / mostNearest);
                // Levels off toward the limit, so that among games the notes speak well of, more still counts.
                double limit = Math.Log(mostNoteFactor);
                double noted = Math.Exp(limit * Math.Tanh(weights.NoteWeight * x.Has.Sum(had => had.Value * preference.GetValueOrDefault(had.Key)) / limit));
                return x.Candidate.Reception * (floor + Math.Pow(match, weights.MatchPower)) * (1 + (weights.MeritShare * x.Candidate.Merit / mostMerit))
                    * noted * tagged[x.Candidate.AppId]
                    * Math.Exp(weights.TasteWeight * taste.GetValueOrDefault(x.Candidate.AppId));
            });
    }

    // How much more, or less, the appraised games most like each game were enjoyed than usual, in deviations from the others
    // being placed.
    private Dictionary<uint, double> Taste(IReadOnlyList<(uint AppId, Dictionary<int, double> Has)> games, RankingInput input, Dictionary<int, Descriptor> known, Dictionary<int, double> rarity)
    {
        List<(uint AppId, Dictionary<int, double> Has, double Value)> appraised = input.Appraisals
            .Where(x => input.Descriptions.ContainsKey(x.Key))
            .Select(x => (x.Key, Has: Contents(Has(input.Descriptions[x.Key], known), known), Enjoyment(x.Value)))
            .Where(x => x.Has.Count > 0)
            .ToList();
        if (appraised.Count < leastAppraised || games.Count == 0)
        {
            return [];
        }

        double usual = appraised.Average(x => x.Value);
        Dictionary<uint, double> spoken = games.ToDictionary(x => x.AppId, x =>
        {
            Dictionary<int, double> has = Contents(x.Has, known);
            List<(double Weight, double Value)> nearest = appraised
                .Where(other => other.AppId != x.AppId)
                .Select(other => (Weight: Math.Pow(Likeness(has, other.Has, rarity), 2), other.Value))
                .OrderByDescending(other => other.Weight)
                .Take(neighbors)
                .ToList();
            return nearest.Sum(other => other.Weight * (other.Value - usual)) / (nearest.Sum(other => other.Weight) + doubt);
        });
        double mean = spoken.Values.Average();
        double deviation = Math.Sqrt(spoken.Values.Average(x => (x - mean) * (x - mean)));
        return deviation <= 0 ? [] : spoken.ToDictionary(x => x.Key, x => Math.Clamp((x.Value - mean) / deviation, -furthestTaste, furthestTaste));
    }

    private double Enjoyment(Appraisal appraisal)
        => appraisal switch
        {
            Appraisal.Favorite => 3,
            Appraisal.Love => 2,
            Appraisal.Like => 1,
            Appraisal.Dislike => -2,
            _ => -3
        };

    private Dictionary<int, double> Contents(Dictionary<int, double> has, Dictionary<int, Descriptor> known)
        => has.Where(x => known[x.Key].Kind == DescriptorKind.Content).ToDictionary();

    // How strongly a game has each descriptor there still is.
    private Dictionary<int, double> Has(GameDescription description, Dictionary<int, Descriptor> known)
        => description.Ratings.Keys
            .Where(known.ContainsKey)
            .Select(x => (Id: x, Strength: description.Strength(x)))
            .Where(x => x.Strength > 0)
            .ToDictionary(x => x.Id, x => x.Strength);

    // What a seed is to be matched in: what it contains, but not how well it does it. What the user liked of it counts over
    // the rest, the more the higher they appraised it, and what they disliked of it is not looked for.
    private Dictionary<int, double> Seed(uint appId, RankingInput input, Dictionary<uint, GameNote> notes, Dictionary<int, Descriptor> known)
    {
        Dictionary<int, double> has = input.Descriptions.GetValueOrDefault(appId) is GameDescription description ? Has(description, known) : [];
        Appraisal? appraisal = Appraised(input.Appraisals, appId);
        foreach (NoteMark mark in notes.GetValueOrDefault(appId)?.Marks ?? [])
        {
            if (!known.ContainsKey(mark.DescriptorId))
            {
                continue;
            }

            if (mark.IsLiked)
            {
                has[mark.DescriptorId] = 1 + LikedImportance(appraisal);
            }
            else
            {
                has.Remove(mark.DescriptorId);
            }
        }

        foreach (int judgment in has.Keys.Where(x => known[x].Kind == DescriptorKind.Judgment).ToList())
        {
            has.Remove(judgment);
        }

        return has;
    }

    private Dictionary<int, double> Rarity(IEnumerable<GameDescription> descriptions, Dictionary<int, Descriptor> known)
    {
        // Among the games checked for a descriptor, so that one just added is not taken for rare.
        Dictionary<int, (int Had, int Checked)> counts = [];
        foreach (GameDescription description in descriptions)
        {
            foreach (int id in description.Ratings.Keys.Where(known.ContainsKey))
            {
                (int had, int seen) = counts.GetValueOrDefault(id);
                counts[id] = (had + (description.Strength(id) >= counted ? 1 : 0), seen + 1);
            }
        }

        return counts.ToDictionary(x => x.Key, x => Math.Clamp(Math.Log((x.Value.Checked + 1.0) / (x.Value.Had + 1.0)), rarityFloor, weights.RarityLimit));
    }

    private Dictionary<int, double> Weigh(Dictionary<int, double> rarity, Dictionary<int, double> preference, Func<double, double> factor)
        => rarity.Keys.Union(preference.Keys).ToDictionary(x => x, x => rarity.GetValueOrDefault(x, rarityFloor) * factor(preference.GetValueOrDefault(x)));

    // What the notes say of each descriptor, above zero where it is liked. Each game that says it adds to it, a liked thing
    // the more the higher the game was appraised, and a disliked one the more the lower.
    private Dictionary<int, double> Preference(IReadOnlyList<GameNote> notes, IReadOnlyDictionary<uint, Appraisal> appraisals, Dictionary<int, Descriptor> known)
        => notes.SelectMany(note => note.Marks.Distinct().Select(mark =>
                (mark.DescriptorId, Said: mark.IsLiked ? LikedImportance(Appraised(appraisals, note.AppId)) : -DislikedImportance(Appraised(appraisals, note.AppId)))))
            .Where(x => known.ContainsKey(x.DescriptorId))
            .GroupBy(x => x.DescriptorId)
            .Select(x => (Id: x.Key, Net: x.Sum(mark => mark.Said)))
            .Where(x => x.Net != 0)
            .ToDictionary(x => x.Id, x => Math.Clamp(x.Net / 2, -mostPreference, mostPreference));

    private Appraisal? Appraised(IReadOnlyDictionary<uint, Appraisal> appraisals, uint appId)
        => appraisals.TryGetValue(appId, out Appraisal appraisal) ? appraisal : null;

    private double LikedImportance(Appraisal? appraisal)
        => appraisal switch
        {
            Appraisal.Favorite => 2,
            Appraisal.Love => 1.5,
            Appraisal.Dislike => 0.75,
            Appraisal.Hate => 0.5,
            _ => 1
        };

    private double DislikedImportance(Appraisal? appraisal)
        => appraisal switch
        {
            Appraisal.Hate => 2,
            Appraisal.Dislike => 1.5,
            Appraisal.Love => 0.75,
            Appraisal.Favorite => 0.5,
            _ => 1
        };

    private double Covered(Dictionary<int, double> shared, Dictionary<int, double> has)
    {
        double total = shared.Values.Sum();
        return total <= 0 ? 0 : shared.Sum(x => x.Value * Math.Min(1, has.GetValueOrDefault(x.Key))) / total;
    }

    private double Nearest(List<Dictionary<int, double>> seeds, Dictionary<int, double> has, Dictionary<int, double> rarity)
        => seeds.Count == 0 ? 0 : seeds.Select(seed => Likeness(seed, has, rarity)).OrderDescending().Take(weights.NearestCount).Average();

    // The share of what either has that both have, weighed by rarity.
    private double Likeness(Dictionary<int, double> first, Dictionary<int, double> second, Dictionary<int, double> rarity)
    {
        double both = 0;
        double either = 0;
        foreach (int id in first.Keys.Union(second.Keys))
        {
            double weight = rarity.GetValueOrDefault(id, rarityFloor);
            double one = Math.Min(1, first.GetValueOrDefault(id));
            double other = Math.Min(1, second.GetValueOrDefault(id));
            both += weight * Math.Min(one, other);
            either += weight * Math.Max(one, other);
        }

        return either <= 0 ? 0 : both / either;
    }
}
