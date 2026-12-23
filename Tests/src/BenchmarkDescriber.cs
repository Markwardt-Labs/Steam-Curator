namespace Markwardt.SteamCurator.Tests;

/// <summary>Has games described into a benchmark's cache, as the app would, up to a number of requests of the AI.</summary>
/// <param name="library">The account.</param>
/// <param name="cache">Keeps the descriptions.</param>
/// <param name="reader">Reads what a game is described from.</param>
/// <param name="ai">Describes.</param>
/// <param name="most">The most requests of the AI.</param>
internal sealed class BenchmarkDescriber(BenchmarkLibrary library, BenchmarkCache cache, IDossierReader reader, IDescriberAi ai, int most)
{
    private readonly int batchSize = 10;
    private readonly int batchesAtOnce = 4;
    private readonly HashSet<uint> undescribed = [];
    private int requests;
    private string? problem;

    /// <summary>Gets what is to be said of the describing done.</summary>
    public string Told => $"requests {requests}, left undescribed {undescribed.Count} {problem}";

    /// <summary>Describes those of some games that the cache has no description of.</summary>
    /// <param name="games">The games.</param>
    /// <param name="cancellation">Abandons the work.</param>
    /// <returns>A task.</returns>
    public async Task Describe(IReadOnlyList<uint> games, CancellationToken cancellation = default)
    {
        List<Descriptor> asked = library.State.Tree.Descriptors.ToList();
        using SemaphoreSlim turns = new(batchesAtOnce, batchesAtOnce);
        await Task.WhenAll(games.Where(x => !cache.Descriptions.ContainsKey(x)).Distinct().ToList().Chunk(batchSize).Select(async batch =>
        {
            await turns.WaitAsync(cancellation);
            try
            {
                if (problem is not null || Volatile.Read(ref requests) >= most)
                {
                    Skip(batch);
                    return;
                }

                Interlocked.Increment(ref requests);
                IReadOnlyDictionary<uint, GameDossier> dossiers = await Read(batch, cancellation);
                IReadOnlyList<GameReading> readings = await ai.Describe(PromptProvider.Claude, asked, dossiers.Values.ToList(), cancellation);
                cache.Keep(readings.Where(x => !x.IsDeclined)
                    .Select(x => new GameDescription { AppId = x.AppId, Ratings = asked.ToDictionary(y => y.Id, y => new DescriptorRating(x.Levels.GetValueOrDefault(y.Id), y.Revision)) })
                    .ToList());
            }
            catch (AiRefusedException)
            {
                Skip(batch);
            }
            catch (SteamStoreException exception)
            {
                TestContext.Current.TestOutputHelper?.WriteLine($"Not read: {string.Join(',', batch)} {exception.Message}");
                Skip(batch);
            }
            catch (AiUnavailableException exception)
            {
                problem = exception.Message;
                Skip(batch);
            }
            finally
            {
                turns.Release();
            }
        }));
    }

    // The store now and then says it is busy, which a run of many minutes should not end on.
    private async Task<IReadOnlyDictionary<uint, GameDossier>> Read(IReadOnlyList<uint> games, CancellationToken cancellation = default)
    {
        for (int tried = 1; ; tried++)
        {
            try
            {
                return await reader.Read(library.Account, games, "US", cancellation);
            }
            catch (SteamStoreException) when (tried < 3)
            {
                await Task.Delay(TimeSpan.FromSeconds(5 * tried), cancellation);
            }
        }
    }

    private void Skip(IReadOnlyList<uint> games)
    {
        lock (undescribed)
        {
            undescribed.UnionWith(games);
        }
    }
}
