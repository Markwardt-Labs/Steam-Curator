namespace Markwardt.SteamCurator.Tests;

/// <summary>
/// For developers: tells how well seed groups find and rank games, on a real library. It makes groups of loved games that
/// belong together, by their store tags and by their descriptors, hides one game of a group from it and from all that is
/// known of the user, and tells whether the rest of the group finds it and how high it ranks. The first test spends the
/// subscription of the signed in AI tool on describing games, a request for every ten, and so only runs when asked for:
/// <code>
/// STEAMCURATOR_BENCHMARK=~/.local/share/SteamCurator dotnet test Tests/Tests.csproj --filter FullyQualifiedName~SeedBenchmark.Measures -- xUnit.Explicit=only
/// </code>
/// The database is copied first and the copy is all that is used. What is read and described is kept in
/// STEAMCURATOR_BENCHMARK_CACHE (~/.cache/steamcurator-benchmark), from which the second test tries other weights at no
/// cost. STEAMCURATOR_BENCHMARK_GROUPS (6, of each kind), _REQUESTS (the most requests of the AI, 400), _SEEDS (app ids
/// of a group to list the suggestions of) and _REPORT change what is done.
/// </summary>
public sealed class SeedBenchmark : IDisposable
{
    private readonly int groupSize = 4;
    private readonly double heldShare = 0.25;
    private readonly double taggedBar = 0.2;
    private readonly double describedBar = 0.25;
    private readonly double leastGain = 0.002;
    private readonly TestStorage storage = new();
    private readonly BenchmarkSession session = new();

    /// <inheritdoc />
    public void Dispose()
        => storage.Dispose();

    /// <summary>Measures the trials with the app's weights.</summary>
    /// <returns>A task.</returns>
    [Fact(Explicit = true)]
    public async Task MeasuresHowSeedGroupsFindAndRankGamesHiddenFromThem()
    {
        CancellationToken cancellation = TestContext.Current.CancellationToken;

        using HttpClient http = session.Http();
        SteamStore store = new(http);
        (BenchmarkLibrary library, BenchmarkCache cache, IReadOnlyList<StoreGame> listings) = await session.Open(store, storage, cancellation);
        cache.Freeze(await new SimilarCache(library.Databases).Count("US", cancellation));
        BenchmarkDescriber describer = session.Describer(library, cache, store, storage, 400);
        SeedTrials trials = new(library, cache, store, listings, describer.Describe);

        string report = session.Setting("REPORT") ?? Path.Combine(session.Folder, "seed-report.txt");
        List<SeedOutcome> outcomes = [];
        StringBuilder text = new();
        foreach (SeedTrial trial in Trials(library))
        {
            SeedOutcome outcome = await trials.Run(trial, new(), new(), true, cancellation);
            outcomes.Add(outcome);
            text.AppendLine(CultureInfo.InvariantCulture, $"{trial.Kind} group {trial.Group} target {Name(library, trial.Target)}: tags {outcome.TagPosition}, described {outcome.Position}, looked further {outcome.WidenedPosition}, of {outcome.Listed}+{outcome.Added}");

            // Written after every trial, so that a run cut short leaves the others.
            await File.WriteAllTextAsync(report, $"{text}{Summary(outcomes)}{describer.Told}\n", cancellation);
        }

        if (session.Setting("SEEDS") is string seeds)
        {
            List<uint> added = seeds.Split(',').Select(x => uint.Parse(x, CultureInfo.InvariantCulture)).ToList();
            (IReadOnlyList<string> first, IReadOnlyList<string> widened) = await trials.List(added, 40, cancellation);
            text.AppendLine($"listed first: {string.Join("; ", first)}");
            text.AppendLine($"listed looked further: {string.Join("; ", widened)}");
        }

        await File.WriteAllTextAsync(report, $"{text}{Summary(outcomes)}{describer.Told}\n", cancellation);
    }

    /// <summary>
    /// Tries other weights on the trials from what was kept, at no cost: one weight at a time, keeping a change only where
    /// it helps both halves of the groups.
    /// </summary>
    /// <returns>A task.</returns>
    [Fact(Explicit = true)]
    public async Task TunesTheWeightsOnWhatWasKept()
    {
        CancellationToken cancellation = TestContext.Current.CancellationToken;
        Mock<ISteamStore> offline = new();
        offline.Setup(x => x.GetSimilar(It.IsAny<uint>(), It.IsAny<IReadOnlyCollection<int>>(), It.IsAny<IReadOnlyCollection<int>>(), It.IsAny<int>(), It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new SteamStoreException("Not kept."));
        offline.Setup(x => x.Search(It.IsAny<StoreSearchQuery>(), It.IsAny<CancellationToken>())).ThrowsAsync(new SteamStoreException("Not kept."));
        offline.Setup(x => x.GetGames(It.IsAny<IReadOnlyCollection<uint>>(), It.IsAny<string>(), It.IsAny<CancellationToken>())).ReturnsAsync([]);
        (BenchmarkLibrary library, BenchmarkCache cache, IReadOnlyList<StoreGame> listings) = await session.Open(offline.Object, storage, cancellation);
        SeedTrials trials = new(library, cache, offline.Object, listings, (_, _) => Task.CompletedTask);
        List<SeedTrial> all = Trials(library);
        string report = session.Setting("REPORT") ?? Path.Combine(session.Folder, "tune-report.txt");
        StringBuilder text = new();

        async Task<double[]> ByTags(TagWeights weights)
        {
            List<(int Group, double Value, double Cut)> found = [];
            foreach (SeedTrial trial in all)
            {
                RecommendationResult result = await trials.Find(trial, weights, cancellation);
                int place = result.Groups[0].Games.TakeWhile(x => x.Game.AppId != trial.Target).Count();
                found.Add((trial.Group, trials.Gain(trial, result.Groups[0].Games), place < Math.Min(trials.Cut, result.Groups[0].Games.Count) ? 1 : 0));
            }

            return [Half(found.Select(x => (x.Group, x.Value)), 0), Half(found.Select(x => (x.Group, x.Value)), 1), found.Average(x => x.Cut)];
        }

        Dictionary<SeedTrial, RecommendationResult> results = [];
        foreach (SeedTrial trial in all)
        {
            results[trial] = await trials.Find(trial, new(), cancellation);
        }

        async Task<double[]> ByDescriptors(RankingWeights weights)
        {
            // Ordering only reads what the trials share, so they are ordered all at once.
            (int Group, double Value)[] found = await Task.WhenAll(all.Select(trial => Task.Run(
                async () => (trial.Group, trials.Gain(trial, await trials.Order(trial, results[trial], weights, cancellation))),
                cancellation)));

            return [Half(found, 0), Half(found, 1)];
        }

        await Tune("before description", new TagWeights(), ByTags, text,
        [
            ("LikenessPower", [1, 3, 4], (x, v) => x with { LikenessPower = v }),
            ("LikenessFloor", [0.1, 0.6, 1], (x, v) => x with { LikenessFloor = v }),
            ("AffinityShare", [0, 0.25, 1], (x, v) => x with { AffinityShare = v }),
            ("AversionShare", [0, 0.8], (x, v) => x with { AversionShare = v })
        ]);
        await File.WriteAllTextAsync(report, text.ToString(), cancellation);
        await Tune("after description", new RankingWeights(), ByDescriptors, text,
        [
            ("PriorPower", [0, 0.25, 1, 1.5], (x, v) => x with { PriorPower = v }),
            ("PriorFloor", [0.01, 0.2, 0.5], (x, v) => x with { PriorFloor = v }),
            ("TagShare", [0, 0.1, 0.4, 0.8, 1.6], (x, v) => x with { TagShare = v }),
            ("MeritShare", [0, 0.15, 0.6, 1.2, 2.4], (x, v) => x with { MeritShare = v }),
            ("MatchPower", [1, 1.5, 3], (x, v) => x with { MatchPower = v }),
            ("SharedPower", [1, 2, 4], (x, v) => x with { SharedPower = v }),
            ("NearestShare", [0, 0.5, 0.75], (x, v) => x with { NearestShare = v }),
            ("NearestCount", [1, 3], (x, v) => x with { NearestCount = (int)v }),
            ("TasteLimit", [1, 2, 3, 5], (x, v) => x with { TasteLimit = v }),
            ("NeighborShare", [0, 0.6, 1], (x, v) => x with { NeighborShare = v }),
            ("ForeignShare", [0, 0.6], (x, v) => x with { ForeignShare = v }),
            ("EssentialFloor", [0.25, 0.6, 1], (x, v) => x with { EssentialFloor = v }),
            ("PairFloor", [0.05, 0.6, 1], (x, v) => x with { PairFloor = v })
        ]);
        await File.WriteAllTextAsync(report, text.ToString(), cancellation);
        TestContext.Current.TestOutputHelper?.WriteLine(text.ToString());
    }

    private async Task Tune<T>(string name, T start, Func<T, Task<double[]>> measure, StringBuilder text, IReadOnlyList<(string Name, double[] Values, Func<T, double, T> Set)> weights)
        where T : class
    {
        T best = start;
        double[] reached = await measure(best);
        text.AppendLine(CultureInfo.InvariantCulture, $"{name}, the app's weights: {Told(reached)}");
        foreach ((string weight, double[] values, Func<T, double, T> set) in weights)
        {
            (T Weights, double[] Reached)? better = null;
            foreach (double value in values)
            {
                double[] measured = await measure(set(best, value));
                text.AppendLine(CultureInfo.InvariantCulture, $"  {weight} {value}: {Told(measured)}");
                if (measured[0] >= reached[0] + leastGain && measured[1] >= reached[1] + leastGain
                    && (better is null || measured[0] + measured[1] > better.Value.Reached[0] + better.Value.Reached[1]))
                {
                    better = (set(best, value), measured);
                }
            }

            if (better is (T, double[]) found)
            {
                (best, reached) = found;
                text.AppendLine(CultureInfo.InvariantCulture, $"  kept a better {weight}");
            }
        }

        text.AppendLine(CultureInfo.InvariantCulture, $"{name}, best: {Told(reached)} {best}");
    }

    private string Told(double[] values)
        => string.Join(" / ", values.Select(x => x.ToString("F4", CultureInfo.InvariantCulture)));

    private double Half(IEnumerable<(int Group, double Value)> found, int half)
        => found.Where(x => x.Group % 2 == half).Select(x => x.Value).DefaultIfEmpty().Average();

    // The same trials whenever they are made of the same library, so that two builds of the app are compared alike.
    private List<SeedTrial> Trials(BenchmarkLibrary library)
    {
        Dictionary<uint, GameDescription> descriptions = library.State.Descriptions.ToDictionary(x => x.AppId);
        Dictionary<int, Descriptor> descriptors = library.State.Tree.Descriptors.ToDictionary(x => x.Id);
        DescriptorMeasure measure = new();
        Dictionary<int, double> rarity = measure.Rarity(descriptions.Values, descriptors);
        List<uint> loved = library.Appraisals
            .Where(x => x.Value >= Appraisal.Love && library.Info.ContainsKey(x.Key) && descriptions.ContainsKey(x.Key))
            .Select(x => x.Key)
            .Order()
            .ToList();
        Dictionary<uint, Dictionary<int, double>> contents = loved.ToDictionary(x => x, x => measure.Contents(measure.Has(descriptions[x], descriptors), descriptors));
        BenchmarkGroups groups = new();
        int count = session.Number("GROUPS", 6);
        List<(string Kind, IReadOnlyList<uint> Games)> made =
        [
            .. groups.Make(loved, groups.ByTags(loved, library.Info), taggedBar, count, groupSize, new Random(1)).Select(x => ("tags", x)),
            .. groups.Make(loved, (x, y) => measure.Likeness(contents[x], contents[y], rarity), describedBar, count, groupSize, new Random(2)).Select(x => ("descriptors", x))
        ];
        List<uint> judged = library.Appraisals.Keys.Concat(library.Dismissals.Where(x => x.Value != Dismissal.Passed).Select(x => x.Key)).Where(library.Info.ContainsKey).Distinct().Order().ToList();
        List<SeedTrial> trials = [];
        for (int group = 0; group < made.Count; group++)
        {
            // The same for every game of a group, so that its trials find much the same games and share their descriptions.
            Random chance = new(100 + group);
            IReadOnlyList<uint> games = made[group].Games;
            List<uint> held = judged.Where(x => !games.Contains(x) && chance.NextDouble() < heldShare).ToList();
            trials.AddRange(games.Select(target => new SeedTrial
            {
                Kind = made[group].Kind,
                Group = group,
                Added = games.Where(x => x != target).ToList(),
                Target = target,
                Hidden = new HashSet<uint>([target, .. held])
            }));
        }

        return trials;
    }

    private string Summary(List<SeedOutcome> outcomes)
    {
        StringBuilder text = new();
        foreach ((string name, List<SeedOutcome> of) in outcomes.GroupBy(x => x.Trial.Kind).Select(x => (x.Key, x.ToList())).Append(("all", outcomes)))
        {
            double Share(Func<SeedOutcome, int> position, int within)
                => of.Average(x => position(x) > 0 && position(x) <= within ? 1.0 : 0);

            double accuracy = of.Select(x => x.Accuracy).Where(x => !double.IsNaN(x)).DefaultIfEmpty(double.NaN).Average();
            text.AppendLine(CultureInfo.InvariantCulture, $"{name}: {of.Count} trials, mean listed {of.Average(x => x.Listed):F0}, {of.Average(x => x.Added):F0} more looked further");
            foreach ((string stage, Func<SeedOutcome, int> position, Func<SeedOutcome, double> gain) in new (string, Func<SeedOutcome, int>, Func<SeedOutcome, double>)[]
            {
                ("store tags only", x => x.TagPosition, x => x.TagGain),
                ("shared cut", x => x.SharedPosition, x => x.SharedGain),
                ("own cut", x => x.Position, x => x.Gain),
                ("looked further", x => x.WidenedPosition, x => x.WidenedGain)
            })
            {
                text.AppendLine(CultureInfo.InvariantCulture, $"  {stage}: found {Share(position, int.MaxValue):P0}, top 20 {Share(position, 20):P0}, top 40 {Share(position, 40):P0}, top 100 {Share(position, 100):P0}, gain {of.Average(gain):F4}");
            }

            text.AppendLine(CultureInfo.InvariantCulture, $"  target described {of.Average(x => x.IsDescribed ? 1.0 : 0):P0}; liked above unwanted {accuracy:F3}");
        }

        return text.ToString();
    }

    private string Name(BenchmarkLibrary library, uint appId)
        => library.Info.GetValueOrDefault(appId)?.Name ?? appId.ToString(CultureInfo.InvariantCulture);
}
