namespace Markwardt.SteamCurator;

/// <summary>
/// The cards of a grid of games. Only these have their descriptions and pictures loaded, the first ones first. A card of
/// which something was saved is shown with it at once, and brought up to date when the store has answered.
/// </summary>
internal interface ICardPage : INotifyPropertyChanged
{
    /// <summary>
    /// Gets the cards. The collection is replaced when another list is shown, and changed in place when the games of the
    /// same list change or more of them are loaded.
    /// </summary>
    ObservableCollection<IGameCard> Cards { get; }

    /// <summary>Gets how many cards are to be shown.</summary>
    ICardRows Rows { get; }

    /// <summary>
    /// Gets or sets what puts a game in a section of the grid, as the header the section has, or null for no sections. The first card, and
    /// each card whose game is in another section than the card before it, starts one, which the grid heads. Sections are only ever told
    /// apart, so they are expected to follow one another.
    /// </summary>
    Func<IGameEntry, SectionHeader>? SectionOf { get; set; }

    /// <summary>
    /// Gets or sets whether cards give their games' details, rather than only their posters. Changing it makes the cards
    /// anew, starting again with the first rows.
    /// </summary>
    bool IsDetailed { get; set; }

    /// <summary>Gets or sets the command the cards offer to have suggestions be less like a game, or null for none.</summary>
    IRelayCommand? LessCommand { get; set; }

    /// <summary>Gets why descriptions and pictures could not be read, or null.</summary>
    string? ErrorMessage { get; }

    /// <summary>Gets the latest loading of what cards show, completed when none is under way.</summary>
    Task Loading { get; }

    /// <summary>Gets the command that reads again what could not be read.</summary>
    IRelayCommand RetryCommand { get; }

    /// <summary>Shows games, keeping the cards of those already shown.</summary>
    /// <param name="games">The games to show, in order, each with why it is shown or empty.</param>
    /// <param name="country">The two letter country code the store is viewed from.</param>
    /// <param name="isReplaced">Whether this is another list, to be read from its start, and not the same one brought up to date.</param>
    void Show(IReadOnlyList<(IGameEntry Entry, string Note)> games, string country, bool isReplaced);

    /// <summary>Asks the store again about the games, bringing the cards up to date as they are, without loading blocks.</summary>
    void Refresh();

    /// <summary>Removes the cards and forgets what has been read.</summary>
    void Reset();
}

/// <inheritdoc cref="ICardPage" />
internal sealed partial class CardPage : ObservableObject, ICardPage
{
    private readonly ISteamStore store;
    private readonly IImageLoader images;
    private readonly ICardCache cache;
    private readonly IGameSizes sizes;

    // How many cards download their pictures at once. One alone would leave most of the connections idle and hold up the
    // rest, and all of them at once would leave the first card waiting nearly as long as the last.
    private readonly int together = 3;
    private readonly SemaphoreSlim turns;

    // What the store has said since the last refresh, so that showing a game again does not ask it again.
    private readonly Dictionary<uint, StoreGameDetails> known = [];
    private CancellationTokenSource reading = new();
    private string country = "US";

    /// <summary>Initializes a new instance of the <see cref="CardPage"/> class.</summary>
    /// <param name="store">Reads what cards show.</param>
    /// <param name="images">Downloads pictures.</param>
    /// <param name="cache">Keeps what the store says between runs.</param>
    /// <param name="sizes">Gives the games shown their sizes.</param>
    public CardPage(ISteamStore store, IImageLoader images, ICardCache cache, IGameSizes sizes)
    {
        this.store = store;
        this.images = images;
        this.cache = cache;
        this.sizes = sizes;
        turns = new(together, together);
        RetryCommand = new RelayCommand(Retry);
    }

    /// <inheritdoc />
    [ObservableProperty]
    public partial ObservableCollection<IGameCard> Cards { get; private set; } = [];

    /// <inheritdoc />
    public ICardRows Rows { get; } = new CardRows();

    /// <inheritdoc />
    public Func<IGameEntry, SectionHeader>? SectionOf
    {
        get;
        set
        {
            field = value;
            Divide(Cards);
        }
    }

    /// <inheritdoc />
    public bool IsDetailed
    {
        get;
        set
        {
            if (SetProperty(ref field, value))
            {
                Rows.Restart();
                Show(Cards.Take(Rows.Count).Select(x => (x.Entry, x.Note)).ToList(), country, true);
            }
        }
    } = true;

    /// <inheritdoc />
    [ObservableProperty]
    public partial string? ErrorMessage { get; private set; }

    /// <inheritdoc />
    public IRelayCommand? LessCommand { get; set; }

    /// <inheritdoc />
    public Task Loading { get; private set; } = Task.CompletedTask;

    /// <inheritdoc />
    public IRelayCommand RetryCommand { get; }

    /// <inheritdoc />
    public void Show(IReadOnlyList<(IGameEntry Entry, string Note)> games, string country, bool isReplaced)
    {
        this.country = country;
        Dictionary<IGameEntry, IGameCard> shown = Cards.ToDictionary(x => x.Entry);
        List<IGameCard> wanted = games
            .Select(x => shown.TryGetValue(x.Entry, out IGameCard? card) && card.Note == x.Note && card.IsPoster != IsDetailed
                ? card
                : new GameCard(x.Entry, x.Note, images, !IsDetailed))
            .ToList();
        foreach (IGameCard card in wanted)
        {
            card.LessCommand = LessCommand;
        }

        List<IGameCard> removed = Cards.Except(wanted).ToList();
        List<IGameCard> added = wanted.Except(Cards).ToList();
        if (isReplaced)
        {
            reading.Cancel();
            reading = new();
            ErrorMessage = null;
            Loading = Task.CompletedTask;
            Cards = new(wanted);
        }
        else
        {
            Reconcile(wanted);
        }

        foreach (IGameCard card in removed)
        {
            card.Release();
        }

        Divide(wanted);

        // Replacing abandons what was being read, so the cards it keeps are asked about again.
        Describe(isReplaced ? wanted : added);
    }

    /// <inheritdoc />
    public void Refresh()
    {
        // Cards still waiting to be shown are being read already, and rely on what has been read of them.
        HashSet<uint> awaited = [.. Cards.Where(x => !x.IsDescribed).Select(x => x.Entry.AppId)];
        foreach (uint appId in known.Keys.Where(x => !awaited.Contains(x)).ToList())
        {
            known.Remove(appId);
        }

        Describe(Cards.Where(x => x.IsDescribed).ToList());
    }

    /// <inheritdoc />
    public void Reset()
    {
        Rows.Restart();
        Show([], country, true);
        known.Clear();
    }

    private void Divide(IReadOnlyList<IGameCard> cards)
    {
        for (int i = 0; i < cards.Count; i++)
        {
            SectionHeader? heading = SectionOf?.Invoke(cards[i].Entry);
            cards[i].Heading = heading is not null && (i == 0 || heading != SectionOf!(cards[i - 1].Entry)) ? heading : null;
        }
    }

    private void Reconcile(List<IGameCard> wanted)
    {
        HashSet<IGameCard> remaining = [.. wanted];
        for (int index = Cards.Count - 1; index >= 0; index--)
        {
            if (!remaining.Contains(Cards[index]))
            {
                Cards.RemoveAt(index);
            }
        }

        HashSet<IGameCard> present = [.. Cards];
        for (int index = 0; index < wanted.Count; index++)
        {
            IGameCard card = wanted[index];
            if (index < Cards.Count && Cards[index] == card)
            {
                continue;
            }

            if (present.Contains(card))
            {
                Cards.Move(Cards.IndexOf(card), index);
            }
            else
            {
                Cards.Insert(index, card);
            }
        }
    }

    private void Retry()
    {
        ErrorMessage = null;
        Describe(Cards);
    }

    private void Describe(IReadOnlyList<IGameCard> cards)
    {
        sizes.Show(cards.Select(x => x.Entry).ToList());

        List<IGameCard> waiting = cards.Where(x => !x.IsDescribed).ToList();

        // Cards shown from what was saved, or before a refresh, that the store has yet to be asked about.
        List<IGameCard> outdated = cards.Where(x => x.IsDescribed && !known.ContainsKey(x.Entry.AppId)).ToList();
        Loading = Task.WhenAll(Loading, Load(waiting, outdated, reading.Token));
    }

    private async Task Load(List<IGameCard> cards, List<IGameCard> outdated, CancellationToken cancellation = default)
    {
        foreach (IGameCard card in cards)
        {
            card.Expect();
        }

        List<Task> filling = [];
        try
        {
            IReadOnlyDictionary<uint, StoreGameDetails> saved = await cache.Load(cards.Select(x => x.Entry.AppId).Where(x => !known.ContainsKey(x)).ToList(), cancellation);
            cancellation.ThrowIfCancellationRequested();
            foreach (IGameCard card in cards)
            {
                if (saved.TryGetValue(card.Entry.AppId, out StoreGameDetails? kept))
                {
                    card.Entry.Info ??= kept.Game;
                }
            }

            // The first cards are asked about on their own, as the store answers sooner about a few games than about many.
            List<IGameCard> unknown = cards.Where(x => !known.ContainsKey(x.Entry.AppId) && !saved.ContainsKey(x.Entry.AppId)).ToList();
            Dictionary<IGameCard, Task> reads = [];
            foreach (List<IGameCard> batch in new[] { unknown.Take(together).ToList(), unknown.Skip(together).ToList() }.Where(x => x.Count > 0))
            {
                Task read = Read(batch, true, cancellation);
                foreach (IGameCard card in batch)
                {
                    reads[card] = read;
                }
            }

            // What can already be shown is asked about meanwhile, and a failure to do so leaves it as it is.
            List<IGameCard> old = [.. cards.Where(x => saved.ContainsKey(x.Entry.AppId)), .. outdated];
            Task check = old.Count > 0 ? Read(old, false, cancellation) : Task.CompletedTask;

            // Those that need no wait first, and otherwise one after another, so that turns are taken in the order of the cards.
            foreach (IGameCard card in cards.OrderBy(reads.ContainsKey))
            {
                if (reads.TryGetValue(card, out Task? read))
                {
                    await read;
                }

                cancellation.ThrowIfCancellationRequested();
                if ((known.GetValueOrDefault(card.Entry.AppId) ?? saved.GetValueOrDefault(card.Entry.AppId)) is StoreGameDetails details)
                {
                    await turns.WaitAsync(cancellation);
                    filling.Add(Fill(card, () => card.Describe(details)));
                }
                else
                {
                    card.Settle();
                }
            }

            await check;
            cancellation.ThrowIfCancellationRequested();
            foreach (IGameCard card in old)
            {
                if (!known.TryGetValue(card.Entry.AppId, out StoreGameDetails? fresh))
                {
                    continue;
                }

                // Information that was only taken from the saved card gives way to what the store says now.
                if (saved.TryGetValue(card.Entry.AppId, out StoreGameDetails? kept) && ReferenceEquals(card.Entry.Info, kept.Game))
                {
                    card.Entry.Info = fresh.Game;
                }

                await turns.WaitAsync(cancellation);
                filling.Add(Fill(card, () => card.Renew(fresh)));
            }
        }
        catch (OperationCanceledException) when (cancellation.IsCancellationRequested)
        {
        }

        await Task.WhenAll(filling);
    }

    private async Task Fill(IGameCard card, Func<Task> show)
    {
        try
        {
            await show();
        }
        catch (Exception exception)
        {
            // Nothing waits for this, so it would otherwise go unseen.
            ErrorMessage = $"Unexpected error: {exception.Message}";
            card.Settle();
        }
        finally
        {
            turns.Release();
        }
    }

    private async Task Read(List<IGameCard> cards, bool isAwaited, CancellationToken cancellation = default)
    {
        try
        {
            IReadOnlyList<StoreGameDetails> read = await store.GetCards(cards.Select(x => x.Entry.AppId).ToList(), country, cancellation);
            cancellation.ThrowIfCancellationRequested();
            foreach (StoreGameDetails details in read)
            {
                known[details.Game.AppId] = details;
            }

            foreach (IGameCard card in cards)
            {
                if (known.TryGetValue(card.Entry.AppId, out StoreGameDetails? details))
                {
                    card.Entry.Info ??= details.Game;
                }
            }

            // Not canceled by showing another list: having been read, it is worth keeping.
            await cache.Save(read, CancellationToken.None);
        }
        catch (OperationCanceledException) when (cancellation.IsCancellationRequested)
        {
        }
        catch (SteamStoreException exception)
        {
            if (isAwaited)
            {
                ErrorMessage = exception.Message;
            }
        }
        catch (Exception exception)
        {
            // Nothing waits for this, so anything else would otherwise go unseen.
            ErrorMessage = $"Unexpected error: {exception.Message}";
        }
    }
}
