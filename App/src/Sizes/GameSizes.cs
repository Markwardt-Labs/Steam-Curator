namespace Markwardt.SteamCurator;

/// <summary>Gives games the space Steam would take to install them, for those shown.</summary>
internal interface IGameSizes
{
    /// <summary>Gets the latest reading of sizes, completed when none is under way.</summary>
    Task Reading { get; }

    /// <summary>
    /// Gives games their sizes, from what is kept and then from Steam. Those asked about while Steam is being asked are asked
    /// about together afterwards. A size that cannot be read is left out, and asked for when the game is next shown.
    /// </summary>
    /// <param name="games">The games.</param>
    void Show(IReadOnlyList<IGameEntry> games);

    /// <summary>Abandons the reading and forgets what has been read.</summary>
    void Reset();
}

/// <inheritdoc />
/// <param name="library">Asks Steam.</param>
/// <param name="cache">Keeps the sizes between runs.</param>
internal sealed class GameSizes(ISteamLibrary library, ISizeCache cache) : IGameSizes
{
    private readonly int batchSize = 200;
    private readonly Dictionary<uint, long> known = [];
    private Dictionary<uint, HashSet<IGameEntry>> wanted = [];
    private CancellationTokenSource reading = new();

    /// <inheritdoc />
    public Task Reading { get; private set; } = Task.CompletedTask;

    /// <inheritdoc />
    public void Show(IReadOnlyList<IGameEntry> games)
    {
        foreach (IGameEntry game in games)
        {
            if (known.TryGetValue(game.AppId, out long bytes))
            {
                game.StoreSize = bytes;
            }
            else if (wanted.TryGetValue(game.AppId, out HashSet<IGameEntry>? waiting))
            {
                waiting.Add(game);
            }
            else
            {
                wanted[game.AppId] = [game];
            }
        }

        if (wanted.Count > 0 && Reading.IsCompleted)
        {
            Reading = Read(wanted, reading.Token);
        }
    }

    /// <inheritdoc />
    public void Reset()
    {
        reading.Cancel();
        reading = new();
        Reading = Task.CompletedTask;
        wanted = [];
        known.Clear();
    }

    // Holds the games it was started for, so that one abandoned touches nothing asked for since.
    private async Task Read(Dictionary<uint, HashSet<IGameEntry>> games, CancellationToken cancellation = default)
    {
        // Posted, so that games shown in the same stroke are asked about together.
        await Task.Yield();
        while (games.Count > 0 && !cancellation.IsCancellationRequested)
        {
            uint[] batch = games.Keys.Take(batchSize).ToArray();
            try
            {
                IReadOnlyDictionary<uint, (long Bytes, bool IsRecent)> kept = await cache.Load(batch, cancellation);
                cancellation.ThrowIfCancellationRequested();
                foreach ((uint appId, (long bytes, bool isRecent)) in kept)
                {
                    Give(games, appId, bytes, isRecent);
                }

                uint[] unread = batch.Where(x => !kept.TryGetValue(x, out (long Bytes, bool IsRecent) size) || !size.IsRecent).ToArray();
                if (unread.Length > 0)
                {
                    IReadOnlyDictionary<uint, long> read = await library.ReadSizes(unread, cancellation);
                    cancellation.ThrowIfCancellationRequested();
                    foreach ((uint appId, long bytes) in read)
                    {
                        Give(games, appId, bytes, true);
                    }

                    await cache.Save(read, cancellation);
                }
            }
            catch (Exception) when (!cancellation.IsCancellationRequested)
            {
                // Nothing waits for this, and a missing size only leaves its mark out.
            }
            catch (OperationCanceledException)
            {
                return;
            }

            foreach (uint appId in batch)
            {
                games.Remove(appId);
            }
        }
    }

    private void Give(Dictionary<uint, HashSet<IGameEntry>> games, uint appId, long bytes, bool isFinal)
    {
        foreach (IGameEntry game in games.GetValueOrDefault(appId) ?? [])
        {
            game.StoreSize = bytes;
        }

        if (isFinal)
        {
            known[appId] = bytes;
        }
    }
}
