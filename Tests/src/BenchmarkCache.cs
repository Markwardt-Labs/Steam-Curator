namespace Markwardt.SteamCurator.Tests;

/// <summary>
/// Keeps in files, for good, what a benchmark read of the store and had the AI describe, so that the same trials can be run
/// again with other weights at no cost.
/// </summary>
/// <param name="folder">Where the files are.</param>
internal sealed class BenchmarkCache(string folder) : ISimilarCache
{
    private readonly JsonSerializerOptions options = new() { IgnoreReadOnlyProperties = true };
    private readonly ConcurrentDictionary<string, IReadOnlyList<StoreGame>> lists = new();
    private readonly Lock writing = new();
    private Dictionary<uint, GameDescription> descriptions = [];
    private string descriptionsFile = string.Empty;

    /// <summary>Gets the descriptions kept for the tree last opened.</summary>
    public IReadOnlyDictionary<uint, GameDescription> Descriptions => descriptions;

    /// <summary>Reads the descriptions kept for a tree. Another tree has its own.</summary>
    /// <param name="tree">The tree.</param>
    public void Open(DescriptorTree tree)
    {
        string asked = string.Join('\n', tree.Descriptors.Select(x => $"{x.Id}|{x.Revision}|{x.Definition}"));
        string key = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(asked)))[..12];
        descriptionsFile = Path.Combine(folder, $"descriptions-{key}.json");
        descriptions = File.Exists(descriptionsFile)
            ? JsonSerializer.Deserialize<List<GameDescription>>(File.ReadAllText(descriptionsFile), options)!.ToDictionary(x => x.AppId)
            : [];
    }

    /// <summary>Keeps some descriptions.</summary>
    /// <param name="found">The descriptions.</param>
    public void Keep(IReadOnlyList<GameDescription> found)
    {
        lock (writing)
        {
            foreach (GameDescription description in found)
            {
                descriptions[description.AppId] = description;
            }

            Write(descriptionsFile, descriptions.Values.OrderBy(x => x.AppId).ToList());
        }
    }

    /// <summary>Keeps how often each game was listed, the first time only, so that later runs weigh it the same.</summary>
    /// <param name="frequencies">The counts.</param>
    public void Freeze(SimilarFrequencies frequencies)
    {
        string file = Path.Combine(folder, "frequencies.json");
        if (!File.Exists(file))
        {
            Write(file, frequencies);
        }
    }

    /// <inheritdoc />
    public Task<IReadOnlyList<StoreGame>?> Load(uint appId, string country, int count, string narrowing, CancellationToken cancellation = default)
    {
        string file = ListFile(appId, country, count, narrowing);
        if (!lists.TryGetValue(file, out IReadOnlyList<StoreGame>? games) && File.Exists(file))
        {
            games = lists[file] = JsonSerializer.Deserialize<List<StoreGame>>(File.ReadAllText(file), options)!;
        }

        return Task.FromResult(games);
    }

    /// <inheritdoc />
    public Task Save(uint appId, string country, int count, string narrowing, IReadOnlyList<StoreGame> games, CancellationToken cancellation = default)
    {
        string file = ListFile(appId, country, count, narrowing);
        lists[file] = games;
        Write(file, games);
        return Task.CompletedTask;
    }

    /// <inheritdoc />
    public Task<SimilarFrequencies> Count(string country, CancellationToken cancellation = default)
    {
        string file = Path.Combine(folder, "frequencies.json");
        return Task.FromResult(File.Exists(file)
            ? JsonSerializer.Deserialize<SimilarFrequencies>(File.ReadAllText(file), options)!
            : new() { Lists = 0, Games = new Dictionary<uint, int>() });
    }

    private string ListFile(uint appId, string country, int count, string narrowing)
    {
        string key = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(narrowing)))[..12];
        return Path.Combine(folder, "similar", string.Create(CultureInfo.InvariantCulture, $"{appId}-{country}-{count}-{key}.json"));
    }

    // Written whole or not at all, as a run may be stopped at any point.
    private void Write<T>(string file, T value)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(file)!);
        string partial = $"{file}.partial";
        File.WriteAllText(partial, JsonSerializer.Serialize(value, options));
        File.Move(partial, file, true);
    }
}
