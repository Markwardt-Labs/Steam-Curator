namespace Markwardt.SteamCurator.Tests;

/// <summary>
/// For developers: has the user say which suggestions are wanted, which hiding games from a group cannot tell, and scores
/// weights by it. The first test writes a page of what several ways of weighing put at the top of each group, mixed and
/// unmarked, so that the marks favor none of them:
/// <code>
/// STEAMCURATOR_BENCHMARK=~/.local/share/SteamCurator STEAMCURATOR_BENCHMARK_RATED="Name=id,id;Other=id" STEAMCURATOR_BENCHMARK_PAGE=~/rate.html dotnet test Tests/Tests.csproj --filter FullyQualifiedName~RatingBenchmark.Writes -- xUnit.Explicit=only
/// </code>
/// STEAMCURATOR_BENCHMARK_MARKS names the file of marks saved from the page, by which the second scores, at no cost:
/// <code>
/// STEAMCURATOR_BENCHMARK=~/.local/share/SteamCurator STEAMCURATOR_BENCHMARK_MARKS=~/Downloads/steam-curator-marks.txt dotnet test Tests/Tests.csproj --filter FullyQualifiedName~RatingBenchmark.Scores -- xUnit.Explicit=only
/// </code>
/// </summary>
public sealed class RatingBenchmark : IDisposable
{
    private readonly int shown = 10;
    private readonly TestStorage storage = new();
    private readonly BenchmarkSession session = new();

    /// <inheritdoc />
    public void Dispose()
        => storage.Dispose();

    /// <summary>Writes the page of suggestions to mark.</summary>
    /// <returns>A task.</returns>
    [Fact(Explicit = true)]
    public async Task WritesSuggestionsToBeMarked()
    {
        CancellationToken cancellation = TestContext.Current.CancellationToken;
        Dictionary<string, uint[]> groups = (session.Setting("RATED") ?? throw new InvalidOperationException("Set STEAMCURATOR_BENCHMARK_RATED to the groups."))
            .Split(';', StringSplitOptions.RemoveEmptyEntries)
            .Select(x => x.Split('=', 2))
            .ToDictionary(x => x[0], x => x[1].Split(',').Select(y => uint.Parse(y, CultureInfo.InvariantCulture)).ToArray());
        string path = session.Setting("PAGE") ?? Path.Combine(session.Folder, "rate.html");
        using HttpClient http = session.Http();
        SteamStore store = new(http);
        (BenchmarkLibrary library, BenchmarkCache cache, IReadOnlyList<StoreGame> listings) = await session.Open(store, storage, cancellation);
        BenchmarkDescriber describer = session.Describer(library, cache, store, storage, 150);
        SeedTrials trials = new(library, cache, store, listings, describer.Describe);

        List<RatingGroup> rated = [];
        foreach ((string name, uint[] added) in groups)
        {
            Dictionary<string, IReadOnlyList<uint>> orders = await Orders(trials, added, Shown(new()), cancellation);
            List<uint> games = orders.Values.SelectMany(x => x.Take(shown)).Distinct().Order().ToList();
            Random chance = new(games.Count);
            games = games.OrderBy(_ => chance.Next()).ToList();
            Dictionary<uint, StoreGameDetails> details = (await store.GetCards(games.Concat(added).ToList(), "US", cancellation)).ToDictionary(x => x.Game.AppId);
            rated.Add(new()
            {
                Name = name,
                Added = added.Where(details.ContainsKey).Select(x => details[x].Game.Name).ToList(),
                Games = games.Where(details.ContainsKey).Select(x => details[x]).ToList()
            });
        }

        await File.WriteAllTextAsync(path, new RatingPage().Write(rated, library.TagNames), cancellation);
        await File.WriteAllTextAsync(Path.Combine(session.Folder, "rated.json"), JsonSerializer.Serialize(groups), cancellation);
        TestContext.Current.TestOutputHelper?.WriteLine($"{string.Join(", ", rated.Select(x => $"{x.Name}: {x.Games.Count}"))}; {describer.Told}");
    }

    /// <summary>Scores ways of weighing by the marks.</summary>
    /// <returns>A task.</returns>
    [Fact(Explicit = true)]
    public async Task ScoresWeightsByTheMarks()
    {
        CancellationToken cancellation = TestContext.Current.CancellationToken;
        RatingMarks marks = new(await File.ReadAllTextAsync(
            session.Setting("MARKS") ?? throw new InvalidOperationException("Set STEAMCURATOR_BENCHMARK_MARKS to the file of marks."), cancellation));
        Dictionary<string, uint[]> groups = JsonSerializer.Deserialize<Dictionary<string, uint[]>>(
            await File.ReadAllTextAsync(Path.Combine(session.Folder, "rated.json"), cancellation))!;
        Mock<ISteamStore> offline = new();
        offline.Setup(x => x.GetSimilar(It.IsAny<uint>(), It.IsAny<IReadOnlyCollection<int>>(), It.IsAny<IReadOnlyCollection<int>>(), It.IsAny<int>(), It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new SteamStoreException("Not kept."));
        offline.Setup(x => x.Search(It.IsAny<StoreSearchQuery>(), It.IsAny<CancellationToken>())).ThrowsAsync(new SteamStoreException("Not kept."));
        offline.Setup(x => x.GetGames(It.IsAny<IReadOnlyCollection<uint>>(), It.IsAny<string>(), It.IsAny<CancellationToken>())).ReturnsAsync([]);
        (BenchmarkLibrary library, BenchmarkCache cache, IReadOnlyList<StoreGame> listings) = await session.Open(offline.Object, storage, cancellation);
        SeedTrials trials = new(library, cache, offline.Object, listings, (_, _) => Task.CompletedTask);

        Dictionary<string, List<(string Group, double Share, int Unmarked, double Accuracy)>> scores = [];
        foreach ((string group, uint[] added) in groups)
        {
            foreach ((string name, IReadOnlyList<uint> order) in await Orders(trials, added, [.. Shown(new()), .. Swept(new())], cancellation))
            {
                if (!scores.TryGetValue(name, out List<(string Group, double Share, int Unmarked, double Accuracy)>? found))
                {
                    scores[name] = found = [];
                }

                (double share, int unmarked) = marks.Top(group, order, shown);
                found.Add((group, share, unmarked, marks.Accuracy(group, order)));
            }
        }

        StringBuilder text = new();
        text.AppendLine(CultureInfo.InvariantCulture, $"{marks.Count} marks; for each group, the share of the top {shown} wanted (and how many of them are not marked), and how often yes is above no");
        List<(string Group, double Share, int Unmarked, double Accuracy)> app = scores["app"];
        foreach ((string name, List<(string Group, double Share, int Unmarked, double Accuracy)> found) in scores.OrderByDescending(x => x.Value.Average(y => y.Accuracy)))
        {
            string each = string.Join(", ", found.Select(x => string.Create(CultureInfo.InvariantCulture, $"{x.Group} {x.Share:P0} ({x.Unmarked}) {x.Accuracy:F3}")));

            // With few groups, a better mean is easily one group's doing.
            string worse = found.Zip(app).Any(x => x.First.Accuracy < x.Second.Accuracy - 0.005) ? string.Empty : " [no group worse]";
            text.AppendLine(CultureInfo.InvariantCulture, $"{name}: mean {found.Average(x => x.Share):P0} {found.Average(x => x.Accuracy):F3}; {each}{worse}");
        }

        await File.WriteAllTextAsync(session.Setting("REPORT") ?? Path.Combine(session.Folder, "rating-report.txt"), text.ToString(), cancellation);
        TestContext.Current.TestOutputHelper?.WriteLine(text.ToString());
    }

    // What the page shows the tops of.
    private List<(string Name, RankingWeights Weights)> Shown(RankingWeights app)
        =>
        [
            ("app", app),
            ("no standing", app with { PriorPower = 0 }),
            ("more standing", app with { PriorPower = 1.5 }),
            ("less required", app with { EssentialFloor = 1 }),
            ("less shared", app with { SharedPower = 1 }),
            ("less standing", app with { PriorPower = 0.25 }),
            ("some required", app with { EssentialFloor = 0.25 }),
            ("match counts less", app with { MatchPower = 1 })
        ];

    // Every weight moved on its own, which marks already made can score.
    private List<(string Name, RankingWeights Weights)> Swept(RankingWeights app)
    {
        List<(string Name, double[] Values, Func<double, RankingWeights> Set)> weights =
        [
            ("PriorPower", [1, 2], x => app with { PriorPower = x }),
            ("PriorFloor", [0.01, 0.2], x => app with { PriorFloor = x }),
            ("TagShare", [0, 1], x => app with { TagShare = x }),
            ("MeritShare", [0, 1, 3], x => app with { MeritShare = x }),
            ("MatchPower", [1.5, 3], x => app with { MatchPower = x }),
            ("SharedPower", [2, 4], x => app with { SharedPower = x }),
            ("NearestShare", [0, 0.5, 0.75], x => app with { NearestShare = x }),
            ("NearestCount", [1, 3], x => app with { NearestCount = (int)x }),
            ("TasteLimit", [1, 2, 3], x => app with { TasteLimit = x }),
            ("NeighborShare", [0, 0.6, 1], x => app with { NeighborShare = x }),
            ("ForeignShare", [0, 0.6], x => app with { ForeignShare = x }),
            ("EssentialFloor", [0.6], x => app with { EssentialFloor = x }),
            ("PairFloor", [0.05, 0.6, 1], x => app with { PairFloor = x }),
            ("AdultShare", [0.4, 1], x => app with { AdultShare = x }),
            ("SexualShare", [1], x => app with { SexualShare = x })
        ];
        return weights.SelectMany(x => x.Values.Select(y => (string.Create(CultureInfo.InvariantCulture, $"{x.Name} {y}"), x.Set(y)))).ToList();
    }

    // The order each way of weighing gives, over the games the app's own would find.
    private async Task<Dictionary<string, IReadOnlyList<uint>>> Orders(
        SeedTrials trials, IReadOnlyList<uint> added, IReadOnlyList<(string Name, RankingWeights Weights)> ways, CancellationToken cancellation = default)
    {
        SeedTrial trial = trials.Untouched(added);
        RecommendationResult first = await trials.Find(trial, new(), cancellation);
        RecommendationResult widened = await trials.Widen(trial, first, new(), new(), cancellation);
        Dictionary<string, IReadOnlyList<uint>> orders = [];
        foreach ((string name, RankingWeights weights) in ways)
        {
            orders[name] = (await trials.Order(trial, widened, weights, cancellation)).Select(x => x.Game.AppId).ToList();
        }

        List<uint> store = first.Groups[0].Games.Select(x => x.Game.AppId).ToList();
        orders["store order"] = store;
        orders["every third from the store"] = Mix(orders["app"], store);
        return orders;
    }

    // Two places of the first order, then one of the second, each game once.
    private List<uint> Mix(IReadOnlyList<uint> first, IReadOnlyList<uint> second)
    {
        Queue<uint> one = new(first);
        Queue<uint> other = new(second);
        HashSet<uint> listed = [];
        List<uint> mixed = [];
        while (one.Count + other.Count > 0)
        {
            Queue<uint> turn = (mixed.Count % 3 == 2 && other.Count > 0) || one.Count == 0 ? other : one;
            uint next = turn.Dequeue();
            if (listed.Add(next))
            {
                mixed.Add(next);
            }
        }

        return mixed;
    }
}
