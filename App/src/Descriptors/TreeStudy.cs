namespace Markwardt.SteamCurator;

/// <summary>What was made of the user's games before changes to the tree are asked for.</summary>
internal sealed record StudiedEvidence
{
    /// <summary>Gets what the AI is to be told.</summary>
    public required TreeEvidence Evidence { get; init; }

    /// <summary>Gets the games chosen to stand for the user's, on which what is suggested is tried.</summary>
    public required IReadOnlyList<uint> Sample { get; init; }
}

/// <summary>
/// Gives the AI more to make descriptors from than names and tags, and tries what it suggests on games before the user is
/// asked to accept it.
/// </summary>
internal interface ITreeStudy
{
    /// <summary>Adds to the evidence what the descriptors are found on and, where asked, what a sample of the games contain.</summary>
    /// <param name="account">The account name.</param>
    /// <param name="country">The two letter country code the store is viewed from.</param>
    /// <param name="provider">The AI tool.</param>
    /// <param name="tree">The tree.</param>
    /// <param name="evidence">The user's games.</param>
    /// <param name="isReading">Whether to read what the games contain.</param>
    /// <param name="noted">The games the user wrote of.</param>
    /// <param name="descriptions">What games were found to be like.</param>
    /// <param name="progress">Told how far it has got.</param>
    /// <param name="cancellation">Abandons the work.</param>
    /// <returns>What was made of it.</returns>
    /// <exception cref="AiUnavailableException">The AI cannot be used for now.</exception>
    /// <exception cref="SteamStoreException">The store could not be read.</exception>
    Task<StudiedEvidence> Study(string account, string country, PromptProvider provider, DescriptorTree tree, TreeEvidence evidence, bool isReading, IReadOnlyCollection<uint> noted, IReadOnlyList<GameDescription> descriptions, Action<ProposalProgress> progress, CancellationToken cancellation = default);

    /// <summary>Checks the sample, and some described games besides, for what the changes would add or redefine.</summary>
    /// <param name="account">The account name.</param>
    /// <param name="country">The two letter country code the store is viewed from.</param>
    /// <param name="provider">The AI tool.</param>
    /// <param name="tree">The tree the changes are to.</param>
    /// <param name="changes">The changes, as they would be made.</param>
    /// <param name="studied">What was made of the user's games.</param>
    /// <param name="descriptions">What games were found to be like.</param>
    /// <param name="progress">Told how far it has got.</param>
    /// <param name="cancellation">Abandons the work.</param>
    /// <returns>The changes, each addition and redefinition of content with how it fared.</returns>
    /// <exception cref="AiUnavailableException">The AI cannot be used for now.</exception>
    /// <exception cref="SteamStoreException">The store could not be read.</exception>
    Task<IReadOnlyList<TreeChange>> Try(string account, string country, PromptProvider provider, DescriptorTree tree, IReadOnlyList<TreeChange> changes, StudiedEvidence studied, IReadOnlyList<GameDescription> descriptions, Action<ProposalProgress> progress, CancellationToken cancellation = default);
}

/// <inheritdoc />
/// <param name="reader">Reads what games are described from.</param>
/// <param name="ai">Reads and checks games.</param>
internal sealed class TreeStudy(IDossierReader reader, IDescriberAi ai) : ITreeStudy
{
    private readonly int batchSize = 10;
    private readonly int batchesAtOnce = 4;
    private readonly int trialLimit = 120;
    private readonly double counted = 0.7;
    private readonly TreeSampler sampler = new();
    private readonly DescriptorSurvey survey = new();

    /// <inheritdoc />
    public async Task<StudiedEvidence> Study(string account, string country, PromptProvider provider, DescriptorTree tree, TreeEvidence evidence, bool isReading, IReadOnlyCollection<uint> noted, IReadOnlyList<GameDescription> descriptions, Action<ProposalProgress> progress, CancellationToken cancellation = default)
    {
        if (tree.Descriptors.Count > 0)
        {
            evidence = evidence with { Usage = survey.Count(tree, descriptions, Wanted(evidence)), Overlaps = survey.Overlaps(tree, descriptions) };
        }

        IReadOnlyList<uint> sample = sampler.Choose(evidence.Games, noted);
        if (!isReading)
        {
            return new() { Evidence = evidence, Sample = sample };
        }

        ConcurrentDictionary<uint, IReadOnlyList<string>> contents = new();
        await InBatches(sample, ProposalStage.Reading, progress, async (batch, stopped) =>
        {
            IReadOnlyDictionary<uint, GameDossier> dossiers = await reader.Read(account, batch, country, stopped);
            List<GameDossier> games = batch.Where(dossiers.ContainsKey).Select(x => dossiers[x]).ToList();
            if (games.Count == 0)
            {
                return;
            }

            try
            {
                foreach (GameObservation observation in await ai.Observe(provider, games, stopped))
                {
                    contents[observation.AppId] = observation.Contents;
                }
            }
            catch (AiRefusedException)
            {
                // The rest still says something.
            }
        }, cancellation);

        List<EvidenceGame> read = evidence.Games.Select(x => contents.TryGetValue(x.AppId, out IReadOnlyList<string>? found) ? x with { Contents = found } : x).ToList();
        evidence = evidence with
        {
            Games = read,
            Contrasts = sampler.Contrast(read)
                .Where(x => x.Wanted.Contents.Count > 0 && x.Unwanted.Contents.Count > 0)
                .Select(x => (x.Wanted.Name, x.Unwanted.Name))
                .ToList()
        };
        return new() { Evidence = evidence, Sample = sample };
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<TreeChange>> Try(string account, string country, PromptProvider provider, DescriptorTree tree, IReadOnlyList<TreeChange> changes, StudiedEvidence studied, IReadOnlyList<GameDescription> descriptions, Action<ProposalProgress> progress, CancellationToken cancellation = default)
    {
        DescriptorTree after = tree.Apply(changes).Tree;
        HashSet<int> touched = [.. changes.Where(x => x.Kind is TreeChangeKind.Add or TreeChangeKind.Redefine).Select(x => x.Id)];
        List<Descriptor> tried = after.Descriptors.Where(x => x.Kind == DescriptorKind.Content && touched.Contains(x.Id)).ToList();
        if (tried.Count == 0)
        {
            return changes;
        }

        // Games beyond the user's own say how common a thing is among what would be suggested, in an order that does not vary.
        HashSet<uint> chosen = [.. studied.Sample];
        List<uint> games =
        [
            .. studied.Sample,
            .. descriptions.Where(x => x.RefusedAt is null && !chosen.Contains(x.AppId))
                .Select(x => x.AppId)
                .OrderBy(x => unchecked(x * 2654435761u))
                .Take(Math.Max(0, trialLimit - studied.Sample.Count))
        ];
        ConcurrentDictionary<uint, GameReading> readings = new();
        await InBatches(games, ProposalStage.Checking, progress, async (batch, stopped) =>
        {
            IReadOnlyDictionary<uint, GameDossier> dossiers = await reader.Read(account, batch, country, stopped);
            List<GameDossier> found = batch.Where(dossiers.ContainsKey).Select(x => dossiers[x]).ToList();
            if (found.Count == 0)
            {
                return;
            }

            try
            {
                foreach (GameReading reading in (await ai.Describe(provider, tried, found, stopped)).Where(x => !x.IsDeclined))
                {
                    readings[reading.AppId] = reading;
                }
            }
            catch (AiRefusedException)
            {
                // Tried on the others.
            }
        }, cancellation);

        if (readings.IsEmpty)
        {
            return changes;
        }

        Dictionary<int, DescriptorTrial> trials = Trials(after, tried, new Dictionary<uint, GameReading>(readings), descriptions, Wanted(studied.Evidence));
        return changes.Select(x => x.Kind is TreeChangeKind.Add or TreeChangeKind.Redefine && trials.TryGetValue(x.Id, out DescriptorTrial? trial) ? x with { Trial = trial } : x).ToList();
    }

    private Dictionary<uint, bool> Wanted(TreeEvidence evidence)
        => evidence.Games.Where(x => x.IsWanted is not null).DistinctBy(x => x.AppId).ToDictionary(x => x.AppId, x => x.IsWanted == true);

    private Dictionary<int, DescriptorTrial> Trials(DescriptorTree after, List<Descriptor> tried, Dictionary<uint, GameReading> readings, IReadOnlyList<GameDescription> descriptions, Dictionary<uint, bool> wanted)
    {
        Dictionary<int, Descriptor> known = after.Descriptors.ToDictionary(x => x.Id);
        Dictionary<int, HashSet<uint>> found = tried.ToDictionary(x => x.Id, x => readings.Values
            .Where(reading => reading.Levels.GetValueOrDefault(x.Id) is DescriptorLevel.Core or DescriptorLevel.Prominent)
            .Select(reading => reading.AppId)
            .ToHashSet());

        // What the rest of the tree was found on among the same games, to tell which of the new say nothing new.
        List<GameDescription> both = descriptions.Where(x => readings.ContainsKey(x.AppId)).ToList();
        HashSet<uint> described = [.. both.Select(x => x.AppId)];
        DescriptorMeasure measure = new();
        List<Dictionary<int, double>> strengths = both.Select(x => measure.Has(x, known)).ToList();
        Dictionary<int, HashSet<uint>> others = after.Descriptors
            .Where(x => x.Kind == DescriptorKind.Content && !found.ContainsKey(x.Id))
            .ToDictionary(x => x.Id, x => Enumerable.Range(0, both.Count).Where(i => strengths[i].GetValueOrDefault(x.Id) >= counted).Select(i => both[i].AppId).ToHashSet());

        return tried.ToDictionary(x => x.Id, x =>
        {
            HashSet<uint> games = found[x.Id];
            bool IsApart(int other)
                => other != x.Id && !known.Ancestors(x.Id).Contains(other) && !known.Ancestors(other).Contains(x.Id);

            HashSet<uint> seen = games.Where(described.Contains).ToHashSet();
            int alike = others.Where(other => IsApart(other.Key) && survey.IsAlike(seen, other.Value)).Select(other => other.Key)
                .Concat(found.Where(other => IsApart(other.Key) && survey.IsAlike(games, other.Value)).Select(other => other.Key))
                .FirstOrDefault();
            return new DescriptorTrial
            {
                Fits = games.Count,
                Checked = readings.Count,
                Wanted = games.Count(game => wanted.TryGetValue(game, out bool isWanted) && isWanted),
                Unwanted = games.Count(game => wanted.TryGetValue(game, out bool isWanted) && !isWanted),
                Alike = alike == 0 ? null : known[alike].Name
            };
        });
    }

    // A few batches at once. A failure stops the rest, so that no more is spent on what will be thrown away.
    private async Task InBatches(IReadOnlyList<uint> games, ProposalStage stage, Action<ProposalProgress> progress, Func<uint[], CancellationToken, Task> work, CancellationToken cancellation = default)
    {
        using CancellationTokenSource stopped = CancellationTokenSource.CreateLinkedTokenSource(cancellation);
        using SemaphoreSlim turns = new(batchesAtOnce, batchesAtOnce);
        Exception? failure = null;
        int done = 0;
        progress(new() { Stage = stage, Total = games.Count });
        await Task.WhenAll(games.Chunk(batchSize).Select(async batch =>
        {
            try
            {
                await turns.WaitAsync(stopped.Token);
                try
                {
                    await work(batch, stopped.Token);
                    progress(new() { Stage = stage, Done = Interlocked.Add(ref done, batch.Length), Total = games.Count });
                }
                finally
                {
                    turns.Release();
                }
            }
            catch (OperationCanceledException) when (stopped.IsCancellationRequested)
            {
            }
            catch (Exception exception)
            {
                Interlocked.CompareExchange(ref failure, exception, null);
                await stopped.CancelAsync();
            }
        }));
        cancellation.ThrowIfCancellationRequested();
        if (failure is not null)
        {
            ExceptionDispatchInfo.Throw(failure);
        }
    }
}
