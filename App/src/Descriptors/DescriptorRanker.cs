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

    // A descriptor no game was checked for counts as a common one.
    private readonly double common = 0.3;

    private readonly TagLikeness likeness = new();
    private readonly NotePreference opinions = new();
    private readonly DescriptorMeasure measure = new();
    private readonly LessLikeness lessLikeness = new();

    // How many of the appraised games most like a game speak for it, how many it takes to speak at all, and how much one must
    // be alike before what is said counts in full.
    private readonly int neighbors = 25;
    private readonly int leastAppraised = 20;
    private readonly double doubt = 0.3;

    // The most deviations from the others that the overall taste tells apart.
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
        Dictionary<int, double> rarity = measure.Rarity(input.Descriptions.Values, known);
        Dictionary<int, double> set = input.SetScores.Where(x => known.ContainsKey(x.Key) && x.Value != 0).ToDictionary(x => x.Key, x => x.Value / 100.0);

        // What was set by hand counts on its own, and so is left out of what the notes say.
        Dictionary<int, double> noted = opinions.Weigh(input.Tree, input.Notes, x => Appraised(input.Appraisals, x))
            .Where(x => !input.SetScores.ContainsKey(x.Key))
            .ToDictionary();
        Dictionary<uint, GameNote> notes = input.Notes.ToDictionary(x => x.AppId);
        List<Dictionary<int, double>> seeds = input.Seeds
            .Select(x => Seed(x, input, notes, known))
            .Where(x => x.Count > 0)
            .ToList();
        Dictionary<int, double> shared = seeds.SelectMany(x => x.Keys).Distinct().ToDictionary(
            x => x,
            x => rarity.GetValueOrDefault(x, common) * Math.Pow(seeds.Average(seed => Math.Min(1, seed.GetValueOrDefault(x))), weights.SharedPower));
        Dictionary<int, double> required = Required(seeds);
        List<int> favored = input.Favored.Where(known.ContainsKey).Distinct().ToList();
        List<Dictionary<int, double>> rejected = input.Rejected
            .Select(x => measure.Contents(measure.Has(input.Descriptions.GetValueOrDefault(x), known), known))
            .Where(x => x.Count > 0)
            .ToList();
        Func<IReadOnlyDictionary<int, double>, double> less = lessLikeness.Against(rejected, seeds, rarity);

        List<(RankingCandidate Candidate, Dictionary<int, double> Has, double Shared, double Nearest)> described = [];
        foreach (RankingCandidate candidate in input.Candidates.DistinctBy(x => x.AppId))
        {
            if (input.Descriptions.GetValueOrDefault(candidate.AppId) is GameDescription description && description.Ratings.Count > 0)
            {
                Dictionary<int, double> has = measure.Has(description, known);
                described.Add((candidate, has, Covered(shared, has), Nearest(seeds, has, rarity)));
            }
        }

        if (described.Count == 0 || (seeds.Count == 0 && noted.Count == 0 && set.Count == 0 && favored.Count == 0 && rejected.Count == 0))
        {
            return new Dictionary<uint, double>();
        }

        IReadOnlyList<double> alike = likeness.Measure(described.Select(x => x.Candidate.Tags).ToList(), input.SeedTags);
        Dictionary<uint, double> taste = Taste(described.Select(x => (x.Candidate.AppId, x.Has)).ToList(), input, known, rarity, noted);
        double mostShared = Math.Max(described.Max(x => x.Shared), double.Epsilon);
        double mostNearest = Math.Max(described.Max(x => x.Nearest), double.Epsilon);
        double mostPrior = input.Candidates.Max(x => x.Prior);
        double mostMerit = Math.Max(input.Candidates.Max(x => x.Merit), double.Epsilon);

        // All that any seed has, to whatever degree, and what the group asks for. Nothing is new while no seed has been described.
        HashSet<int> familiar = [.. input.Seeds.SelectMany(x => measure.Has(input.Descriptions.GetValueOrDefault(x), known).Keys)];
        bool isSeedKnown = familiar.Count > 0;
        familiar.UnionWith(favored);
        bool isAdultWelcome = input.IsAdultWelcome || favored.Any(x => known[x].IsSexual);
        bool isSexualWelcome = isAdultWelcome || familiar.Any(x => known[x].IsSexual);
        return described.Zip(alike).ToDictionary(
            x => x.First.Candidate.AppId,
            x =>
            {
                (RankingCandidate candidate, Dictionary<int, double> has, double covered, double nearest) = x.First;
                double match = seeds.Count == 0 ? 1 : ((1 - weights.NearestShare) * covered / mostShared) + (weights.NearestShare * nearest / mostNearest);
                double unwanted = less(measure.Contents(has, known)) * (candidate.IsAdult && !isAdultWelcome ? weights.AdultShare : 1);
                if (isSeedKnown)
                {
                    unwanted *= Unfamiliar(familiar, isSexualWelcome, has, known, rarity);
                }

                return candidate.Reception * unwanted * Favor(favored, has) * (floor + Math.Pow(match, weights.MatchPower)) * Gate(required, has, rarity, seeds.Count)
                    * (1 + (weights.MeritShare * candidate.Merit / mostMerit))
                    * (1 + (weights.TagShare * (x.Second - 0.5)))
                    * Standing(candidate.Prior, mostPrior)
                    * Math.Pow(weights.TasteLimit, taste.GetValueOrDefault(candidate.AppId) / furthestTaste)
                    * SetByHand(set, has);
            });
    }

    // What how a game stood before description does to its score, which is nothing where none of them stood anywhere.
    private double Standing(double prior, double most)
        => most <= 0 ? 1 : Math.Pow(weights.PriorFloor + (prior / most), weights.PriorPower);

    // What a game keeps of its score for being built on what no seed has at all, above all where that is sexual content.
    private double Unfamiliar(HashSet<int> familiar, bool isSexualWelcome, Dictionary<int, double> has, Dictionary<int, Descriptor> known, Dictionary<int, double> rarity)
    {
        List<int> core = has.Where(x => x.Value >= 1 && known[x.Key].Kind == DescriptorKind.Content).Select(x => x.Key).ToList();
        double whole = core.Sum(x => rarity.GetValueOrDefault(x, common));
        double foreign = whole <= 0 ? 0 : core.Where(x => !familiar.Contains(x)).Sum(x => rarity.GetValueOrDefault(x, common)) / whole;
        double kept = 1 - (weights.ForeignShare * foreign);
        return !isSexualWelcome && core.Any(x => known[x].IsSexual) ? kept * weights.SexualShare : kept;
    }

    private double Favor(List<int> favored, Dictionary<int, double> has)
        => Math.Min(weights.FavorLimit, favored.Aggregate(1.0, (factor, x) => factor * (1 + ((weights.FavorWeight - 1) * Math.Min(1, has.GetValueOrDefault(x))))));

    // What nearly every seed has strongly, each with the least strength any of them has it in. One seed shares nothing.
    private Dictionary<int, double> Required(List<Dictionary<int, double>> seeds)
    {
        if (seeds.Count < 2)
        {
            return [];
        }

        int needed = (int)Math.Ceiling(weights.EssentialShare * seeds.Count);
        return seeds.SelectMany(x => x.Keys).Distinct()
            .Select(x => (Id: x, Strengths: seeds.Select(seed => seed.GetValueOrDefault(x)).Where(strength => strength >= weights.EssentialStrength).ToList()))
            .Where(x => x.Strengths.Count >= needed)
            .ToDictionary(x => x.Id, x => Math.Min(1, x.Strengths.Min()));
    }

    // What a game keeps of its score for how much it has of what the seeds all have.
    private double Gate(Dictionary<int, double> required, Dictionary<int, double> has, Dictionary<int, double> rarity, int seedCount)
    {
        if (required.Count == 0)
        {
            return 1;
        }

        // Weighed by the square of rarity, so that the generalities several games happen to share count for little beside what
        // sets them apart.
        double Telling(int id)
            => Math.Pow(rarity.GetValueOrDefault(id, common), 2);

        double covered = required.Sum(x => Telling(x.Key) * Math.Min(1, has.GetValueOrDefault(x.Key) / x.Value)) / required.Keys.Sum(Telling);
        double kept = seedCount == 2 ? weights.PairFloor : weights.EssentialFloor;
        return kept + ((1 - kept) * Math.Pow(covered, seedCount == 2 ? 2 : 3));
    }

    private double SetByHand(Dictionary<int, double> set, Dictionary<int, double> has)
    {
        double limit = Math.Log(weights.SetLimit);
        return Math.Exp(Math.Clamp(Math.Log(weights.SetWeight) * set.Sum(x => x.Value * has.GetValueOrDefault(x.Key)), -limit, limit));
    }

    // How much more, or less, each game suits the user's taste than the others being placed, in deviations from them: by what
    // the notes say of what it has, and by what the appraised games most like it were thought of.
    private Dictionary<uint, double> Taste(
        IReadOnlyList<(uint AppId, Dictionary<int, double> Has)> games, RankingInput input, Dictionary<int, Descriptor> known, Dictionary<int, double> rarity, Dictionary<int, double> noted)
    {
        // Over what a game has of everything, so that being described at length is not taken for being liked.
        Dictionary<uint, double> said = Deviations(games.ToDictionary(x => x.AppId, x =>
            x.Has.Sum(had => had.Value * noted.GetValueOrDefault(had.Key)) / Math.Sqrt(Math.Max(1, x.Has.Values.Sum()))));
        Dictionary<uint, double> kin = Deviations(Neighbors(games, input, known, rarity));
        return games.ToDictionary(
            x => x.AppId,
            x => Math.Clamp(((1 - weights.NeighborShare) * said.GetValueOrDefault(x.AppId)) + (weights.NeighborShare * kin.GetValueOrDefault(x.AppId)), -furthestTaste, furthestTaste));
    }

    // How much more, or less, the appraised games most like each game were enjoyed than usual.
    private Dictionary<uint, double> Neighbors(
        IReadOnlyList<(uint AppId, Dictionary<int, double> Has)> games, RankingInput input, Dictionary<int, Descriptor> known, Dictionary<int, double> rarity)
    {
        List<(uint AppId, Dictionary<int, double> Has, double Value)> appraised = input.Appraisals
            .Where(x => input.Descriptions.ContainsKey(x.Key))
            .Select(x => (x.Key, Has: measure.Contents(measure.Has(input.Descriptions[x.Key], known), known), Enjoyment(x.Value)))
            .Where(x => x.Has.Count > 0)
            .ToList();
        if (appraised.Count < leastAppraised)
        {
            return [];
        }

        double usual = appraised.Average(x => x.Value);
        return games.ToDictionary(x => x.AppId, x =>
        {
            // The same for whichever seeds it is being placed among.
            if (input.Neighbors.TryGetValue(x.AppId, out double found))
            {
                return found;
            }

            Dictionary<int, double> has = measure.Contents(x.Has, known);
            List<(double Weight, double Value)> nearest = appraised
                .Where(other => other.AppId != x.AppId)
                .Select(other => (Weight: Math.Pow(measure.Likeness(has, other.Has, rarity), 2), other.Value))
                .OrderByDescending(other => other.Weight)
                .Take(neighbors)
                .ToList();
            return input.Neighbors[x.AppId] = nearest.Sum(other => other.Weight * (other.Value - usual)) / (nearest.Sum(other => other.Weight) + doubt);
        });
    }

    private Dictionary<uint, double> Deviations(Dictionary<uint, double> values)
    {
        if (values.Count == 0)
        {
            return [];
        }

        double mean = values.Values.Average();
        double deviation = Math.Sqrt(values.Values.Average(x => (x - mean) * (x - mean)));
        return deviation <= 1e-9 ? [] : values.ToDictionary(x => x.Key, x => (x.Value - mean) / deviation);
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

    // What a seed is to be matched in: what it contains, but not how well it does it. What the user liked of it counts as
    // being had in full, and what they disliked of it is not looked for.
    private Dictionary<int, double> Seed(uint appId, RankingInput input, Dictionary<uint, GameNote> notes, Dictionary<int, Descriptor> known)
    {
        Dictionary<int, double> has = measure.Has(input.Descriptions.GetValueOrDefault(appId), known);
        foreach (NoteMark mark in notes.GetValueOrDefault(appId)?.Marks ?? [])
        {
            // What was set by hand says how the descriptor is liked, whatever was written of this game.
            if (!known.ContainsKey(mark.DescriptorId) || input.SetScores.ContainsKey(mark.DescriptorId))
            {
                continue;
            }

            if (mark.IsLiked)
            {
                foreach (int liked in known.Ancestors(mark.DescriptorId).Prepend(mark.DescriptorId))
                {
                    has[liked] = 1;
                }
            }
            else
            {
                has.Remove(mark.DescriptorId);
            }
        }

        // Nor is any finer kind of what is disliked looked for.
        foreach (int disliked in has.Keys.Where(x => known.Ancestors(x).Prepend(x).Any(y => input.SetScores.GetValueOrDefault(y) < 0)).ToList())
        {
            has.Remove(disliked);
        }

        return measure.Contents(has, known);
    }

    private Appraisal? Appraised(IReadOnlyDictionary<uint, Appraisal> appraisals, uint appId)
        => appraisals.TryGetValue(appId, out Appraisal appraisal) ? appraisal : null;

    private double Covered(Dictionary<int, double> shared, Dictionary<int, double> has)
    {
        double total = shared.Values.Sum();
        return total <= 0 ? 0 : shared.Sum(x => x.Value * Math.Min(1, has.GetValueOrDefault(x.Key))) / total;
    }

    private double Nearest(List<Dictionary<int, double>> seeds, Dictionary<int, double> has, Dictionary<int, double> rarity)
        => seeds.Count == 0 ? 0 : seeds.Select(seed => measure.Likeness(seed, has, rarity)).OrderDescending().Take(weights.NearestCount).Average();
}
