namespace Markwardt.SteamCurator;

/// <summary>
/// The cards of the page of games on screen. Only these have their descriptions and pictures loaded, the first ones first.
/// </summary>
internal interface ICardPage : INotifyPropertyChanged
{
    /// <summary>
    /// Gets the cards. The collection is replaced when another page is turned to, and changed in place when the games
    /// of the same page change.
    /// </summary>
    ObservableCollection<IGameCard> Cards { get; }

    /// <summary>Gets why descriptions and pictures could not be read, or null.</summary>
    string? ErrorMessage { get; }

    /// <summary>Gets the latest loading of what cards show, completed when none is under way.</summary>
    Task Loading { get; }

    /// <summary>Gets the command that reads again what could not be read.</summary>
    IRelayCommand RetryCommand { get; }

    /// <summary>Shows games, keeping the cards of those already shown.</summary>
    /// <param name="games">The games of the page, in order, each with why it is shown or empty.</param>
    /// <param name="country">The two letter country code the store is viewed from.</param>
    /// <param name="isTurned">Whether this is another page, to be read from its start, and not the same one brought up to date.</param>
    void Show(IReadOnlyList<(IGameEntry Entry, string Note)> games, string country, bool isTurned);

    /// <summary>Removes the cards and forgets what has been read.</summary>
    void Reset();
}

/// <inheritdoc cref="ICardPage" />
internal sealed partial class CardPage : ObservableObject, ICardPage
{
    private readonly ISteamStore store;
    private readonly IImageLoader images;

    // How many cards download their pictures at once. One alone would leave most of the connections idle and hold up the
    // page, and all of them at once would leave the first card waiting nearly as long as the last.
    private readonly int together = 3;
    private readonly SemaphoreSlim turns;

    // Kept so that turning back to a page does not ask the store again.
    private readonly Dictionary<uint, StoreGameDetails> known = [];
    private CancellationTokenSource reading = new();
    private string country = "US";

    /// <summary>Initializes a new instance of the <see cref="CardPage"/> class.</summary>
    /// <param name="store">Reads what cards show.</param>
    /// <param name="images">Downloads pictures.</param>
    public CardPage(ISteamStore store, IImageLoader images)
    {
        this.store = store;
        this.images = images;
        turns = new(together, together);
        RetryCommand = new RelayCommand(Retry);
    }

    /// <inheritdoc />
    [ObservableProperty]
    public partial ObservableCollection<IGameCard> Cards { get; private set; } = [];

    /// <inheritdoc />
    [ObservableProperty]
    public partial string? ErrorMessage { get; private set; }

    /// <inheritdoc />
    public Task Loading { get; private set; } = Task.CompletedTask;

    /// <inheritdoc />
    public IRelayCommand RetryCommand { get; }

    /// <inheritdoc />
    public void Show(IReadOnlyList<(IGameEntry Entry, string Note)> games, string country, bool isTurned)
    {
        this.country = country;
        Dictionary<IGameEntry, IGameCard> shown = Cards.ToDictionary(x => x.Entry);
        List<IGameCard> wanted = games
            .Select(x => shown.TryGetValue(x.Entry, out IGameCard? card) && card.Note == x.Note ? card : new GameCard(x.Entry, x.Note, images))
            .ToList();
        List<IGameCard> removed = Cards.Except(wanted).ToList();
        List<IGameCard> added = wanted.Except(Cards).ToList();
        if (isTurned)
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

        // A turn abandons what was being read, so the cards it keeps are asked about again.
        Describe(isTurned ? wanted : added);
    }

    /// <inheritdoc />
    public void Reset()
    {
        Show([], country, true);
        known.Clear();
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
        List<IGameCard> waiting = cards.Where(x => !x.IsDescribed).ToList();
        Loading = Task.WhenAll(Loading, Load(waiting, reading.Token));
    }

    private async Task Load(List<IGameCard> cards, CancellationToken cancellation = default)
    {
        foreach (IGameCard card in cards)
        {
            card.Expect();
        }

        // The first cards are asked about on their own, as the store answers sooner about a few games than about many.
        List<IGameCard> unknown = cards.Where(x => !known.ContainsKey(x.Entry.AppId)).ToList();
        Dictionary<IGameCard, Task> reads = [];
        foreach (List<IGameCard> batch in new[] { unknown.Take(together).ToList(), unknown.Skip(together).ToList() }.Where(x => x.Count > 0))
        {
            Task read = Read(batch, cancellation);
            foreach (IGameCard card in batch)
            {
                reads[card] = read;
            }
        }

        List<Task> filling = [];
        try
        {
            // One after another, so that turns are taken in the order of the cards.
            foreach (IGameCard card in cards)
            {
                if (reads.TryGetValue(card, out Task? read))
                {
                    await read;
                }

                cancellation.ThrowIfCancellationRequested();
                if (known.TryGetValue(card.Entry.AppId, out StoreGameDetails? details))
                {
                    await turns.WaitAsync(cancellation);
                    filling.Add(Fill(card, details));
                }
                else
                {
                    card.Settle();
                }
            }
        }
        catch (OperationCanceledException) when (cancellation.IsCancellationRequested)
        {
        }

        await Task.WhenAll(filling);
    }

    private async Task Fill(IGameCard card, StoreGameDetails details)
    {
        try
        {
            await card.Describe(details);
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

    private async Task Read(List<IGameCard> cards, CancellationToken cancellation = default)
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
        }
        catch (OperationCanceledException) when (cancellation.IsCancellationRequested)
        {
        }
        catch (SteamStoreException exception)
        {
            ErrorMessage = exception.Message;
        }
        catch (Exception exception)
        {
            // Nothing waits for this, so anything else would otherwise go unseen.
            ErrorMessage = $"Unexpected error: {exception.Message}";
        }
    }
}
