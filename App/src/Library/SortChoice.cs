namespace Markwardt.SteamCurator;

/// <summary>The choice of what listed games are ordered by.</summary>
internal interface ISortChoice : INotifyPropertyChanged
{
    /// <summary>Raised when the user changes the choice.</summary>
    event Action? Changed;

    /// <summary>Gets what is chosen.</summary>
    GameSort Value { get; }

    /// <summary>Gets the number the <see cref="GameSort.Random"/> order is made from, which is new each time that order is chosen.</summary>
    int Seed { get; }

    /// <summary>Gets the name of what is chosen, or empty.</summary>
    string Summary { get; }

    /// <summary>Gets the buttons that choose an order, and unchoose it when pressed again.</summary>
    IReadOnlyList<IFilterShortcut> Choices { get; }

    /// <summary>Chooses an order in place of what was chosen, without raising <see cref="Changed"/>.</summary>
    /// <param name="value">The order.</param>
    void Choose(GameSort value);
}

/// <inheritdoc cref="ISortChoice" />
internal sealed class SortChoice : ObservableObject, ISortChoice
{
    private readonly Random random;

    /// <summary>Initializes a new instance of the <see cref="SortChoice"/> class.</summary>
    /// <param name="random">Chooses the seed of the random order, or null to use the shared source.</param>
    public SortChoice(Random? random = null)
    {
        this.random = random ?? Random.Shared;
        Choices =
        [
            Offer(GameSort.Appraisal, "Appraisal"),
            Offer(GameSort.Tracking, "Tracking"),
            Offer(GameSort.Rating, "Rating"),
            Offer(GameSort.Price, "Price"),
            Offer(GameSort.Discount, "Discount"),
            Offer(GameSort.LastPlayed, "Last Played"),
            Offer(GameSort.Playtime, "Playtime"),
            Offer(GameSort.Size, "Size On Disk"),
            Offer(GameSort.ReleaseDate, "Release Date"),
            Offer(GameSort.Alphabetical, "Alphabetical"),
            Offer(GameSort.Random, "Random")
        ];
    }

    /// <inheritdoc />
    public event Action? Changed;

    /// <inheritdoc />
    public GameSort Value { get; private set; }

    /// <inheritdoc />
    public int Seed { get; private set; }

    /// <inheritdoc />
    public string Summary => Choices.FirstOrDefault(x => x.IsChosen)?.Label ?? string.Empty;

    /// <inheritdoc />
    public IReadOnlyList<IFilterShortcut> Choices { get; }

    /// <inheritdoc />
    public void Choose(GameSort value)
    {
        Value = value;
        if (value == GameSort.Random)
        {
            Seed = random.Next();
        }

        OnPropertyChanged(nameof(Value));
        OnPropertyChanged(nameof(Summary));
        foreach (IFilterShortcut choice in Choices)
        {
            choice.Refresh();
        }
    }

    private IFilterShortcut Offer(GameSort value, string name)
        => new FilterShortcut(name, () => Value == value, () => Toggle(value));

    private void Toggle(GameSort value)
    {
        Choose(Value == value ? GameSort.Default : value);
        Changed?.Invoke();
    }
}
