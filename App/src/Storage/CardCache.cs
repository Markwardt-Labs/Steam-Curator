namespace Markwardt.SteamCurator;

/// <summary>
/// Keeps what the store said that cards show, in the database of the account in use, so that a card can be shown before
/// the store has answered. It is only a copy, so its failures cost no more than the wait it saves.
/// </summary>
internal interface ICardCache
{
    /// <summary>Reads what is kept about games.</summary>
    /// <param name="appIds">The games.</param>
    /// <param name="cancellation">Abandons the read.</param>
    /// <returns>What is kept, by application id, without the games nothing is kept of.</returns>
    Task<IReadOnlyDictionary<uint, StoreGameDetails>> Load(IReadOnlyCollection<uint> appIds, CancellationToken cancellation = default);

    /// <summary>Keeps what the store said, writing only what differs from what is kept.</summary>
    /// <param name="cards">What it said.</param>
    /// <param name="cancellation">Abandons the write.</param>
    /// <returns>A task that completes when it is kept.</returns>
    Task Save(IReadOnlyList<StoreGameDetails> cards, CancellationToken cancellation = default);
}

/// <inheritdoc cref="ICardCache" />
/// <param name="databases">The accounts' databases.</param>
internal sealed class CardCache(IAccountDatabases databases) : ICardCache
{
    private readonly JsonSerializerOptions options = new() { IgnoreReadOnlyProperties = true };

    /// <inheritdoc />
    public async Task<IReadOnlyDictionary<uint, StoreGameDetails>> Load(IReadOnlyCollection<uint> appIds, CancellationToken cancellation = default)
    {
        Dictionary<uint, StoreGameDetails> none = [];
        if (databases.Current is not string account || appIds.Count == 0)
        {
            return none;
        }

        try
        {
            return await databases.Run(account, connection => Read(connection, appIds), cancellation);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or InvalidDataException)
        {
            return none;
        }
    }

    /// <inheritdoc />
    public async Task Save(IReadOnlyList<StoreGameDetails> cards, CancellationToken cancellation = default)
    {
        if (databases.Current is not string account || cards.Count == 0)
        {
            return;
        }

        try
        {
            await databases.Run(
                account,
                connection => connection.Transact(() =>
                {
                    foreach (StoreGameDetails card in cards)
                    {
                        connection.Execute(
                            "INSERT INTO cards (app_id, json) VALUES ($0, $1) ON CONFLICT (app_id) DO UPDATE SET json = excluded.json WHERE json <> excluded.json",
                            [card.Game.AppId, JsonSerializer.Serialize(card, options)]);
                    }
                }),
                cancellation);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or InvalidDataException)
        {
        }
    }

    private Dictionary<uint, StoreGameDetails> Read(SqliteConnection connection, IReadOnlyCollection<uint> appIds)
    {
        Dictionary<uint, StoreGameDetails> cards = [];
        foreach (uint appId in appIds)
        {
            if (connection.Scalar("SELECT json FROM cards WHERE app_id = $0", [appId]) is not string json)
            {
                continue;
            }

            try
            {
                // One that cannot be read is as good as not kept, and is written anew once the store has answered.
                if (JsonSerializer.Deserialize<StoreGameDetails>(json, options) is { Game: not null, ShortDescription: not null, Description: not null, ScreenshotUrls: not null } card)
                {
                    cards[appId] = card;
                }
            }
            catch (JsonException)
            {
            }
        }

        return cards;
    }
}
