namespace Markwardt.SteamCurator;

/// <summary>Which games are shown by how they belong to the account: any of those included, and none of those excluded.</summary>
internal interface IOwnershipFilter : INotifyPropertyChanged
{
    /// <summary>Raised when the user changes a choice.</summary>
    event Action? Changed;

    /// <summary>Gets the choices offered, whose ids are <see cref="GameOwnership"/> values.</summary>
    IReadOnlyList<ITagChoice> Choices { get; }

    /// <summary>Gets what games must have at least one of, or none for any game.</summary>
    GameOwnership Included { get; }

    /// <summary>Gets what games must not have any of.</summary>
    GameOwnership Excluded { get; }

    /// <summary>Gets how many choices are included or excluded.</summary>
    int ChosenCount { get; }

    /// <summary>Gets a short wording of what is chosen, or nothing.</summary>
    string Summary { get; }

    /// <summary>Chooses these in place of what was chosen, without raising <see cref="Changed"/>.</summary>
    /// <param name="included">What games must have at least one of.</param>
    /// <param name="excluded">What games must not have. Exclusion wins over inclusion.</param>
    void Choose(GameOwnership included, GameOwnership excluded);

    /// <summary>Tells whether a game passes what is chosen.</summary>
    /// <param name="ownership">How the game belongs to the account.</param>
    /// <returns>Whether to show it.</returns>
    bool Matches(GameOwnership ownership);

    /// <summary>Takes down what is chosen now, for work that later choices must leave alone.</summary>
    /// <returns>Tells whether a game passes it.</returns>
    Func<GameOwnership, bool> Snapshot();

    /// <summary>Unchooses everything, without raising <see cref="Changed"/>.</summary>
    void Reset();
}

/// <inheritdoc cref="IOwnershipFilter" />
internal sealed class OwnershipFilter : ObservableObject, IOwnershipFilter
{
    /// <summary>Initializes a new instance of the <see cref="OwnershipFilter"/> class.</summary>
    public OwnershipFilter()
    {
        Choices = [Choice(GameOwnership.Owned, "Owned"), Choice(GameOwnership.Shared, "Shared"), Choice(GameOwnership.Wishlisted, "Wishlisted")];
    }

    /// <inheritdoc />
    public event Action? Changed;

    /// <inheritdoc />
    public IReadOnlyList<ITagChoice> Choices { get; }

    /// <inheritdoc />
    public GameOwnership Included => Combine(x => x.IsIncluded);

    /// <inheritdoc />
    public GameOwnership Excluded => Combine(x => x.IsExcluded);

    /// <inheritdoc />
    public int ChosenCount => Choices.Count(x => x.IsIncluded || x.IsExcluded);

    /// <inheritdoc />
    public string Summary => string.Join(", ", Choices.Where(x => x.IsIncluded || x.IsExcluded).Select(x => x.IsIncluded ? x.Name : $"no {x.Name}"));

    /// <inheritdoc />
    public void Choose(GameOwnership included, GameOwnership excluded)
    {
        foreach (ITagChoice choice in Choices)
        {
            bool isExcluded = (excluded & (GameOwnership)choice.Id) != GameOwnership.None;
            choice.Set(!isExcluded && (included & (GameOwnership)choice.Id) != GameOwnership.None, isExcluded);
        }

        Count();
    }

    /// <inheritdoc />
    public bool Matches(GameOwnership ownership)
        => Snapshot()(ownership);

    /// <inheritdoc />
    public Func<GameOwnership, bool> Snapshot()
    {
        GameOwnership included = Included;
        GameOwnership excluded = Excluded;
        return ownership => (included == GameOwnership.None || (ownership & included) != GameOwnership.None)
            && (ownership & excluded) == GameOwnership.None;
    }

    /// <inheritdoc />
    public void Reset()
    {
        foreach (ITagChoice choice in Choices)
        {
            choice.Reset();
        }

        Count();
    }

    private ITagChoice Choice(GameOwnership ownership, string name)
    {
        TagChoice choice = new(new() { Id = (int)ownership, Name = name });
        choice.Changed += () =>
        {
            Count();
            Changed?.Invoke();
        };
        return choice;
    }

    private void Count()
    {
        OnPropertyChanged(nameof(ChosenCount));
        OnPropertyChanged(nameof(Summary));
    }

    private GameOwnership Combine(Func<ITagChoice, bool> isChosen)
        => Choices.Where(isChosen).Aggregate(GameOwnership.None, (ownership, x) => ownership | (GameOwnership)x.Id);
}
