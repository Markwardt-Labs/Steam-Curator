namespace Markwardt.SteamCurator;

/// <summary>The choice of traits that listed games must and must not have.</summary>
internal interface ITraitFilter : INotifyPropertyChanged
{
    /// <summary>Raised when the chosen traits change.</summary>
    event Action? Changed;

    /// <summary>Gets one choice for each trait, whose id is the trait's value.</summary>
    IReadOnlyList<ITagChoice> Choices { get; }

    /// <summary>Gets the traits games must all have.</summary>
    GameTraits Included { get; }

    /// <summary>Gets the traits games must not have any of.</summary>
    GameTraits Excluded { get; }

    /// <summary>Gets how many traits are chosen, included and excluded together.</summary>
    int ChosenCount { get; }

    /// <summary>Gets a few words for what is chosen, or empty.</summary>
    string Summary { get; }

    /// <summary>Includes and excludes exactly the given traits, without raising <see cref="Changed"/>.</summary>
    /// <param name="included">The traits games must all have.</param>
    /// <param name="excluded">The traits games must not have any of, which wins over including them.</param>
    void Choose(GameTraits included, GameTraits excluded);

    /// <summary>Tells whether a game with the given traits passes the filter.</summary>
    /// <param name="traits">The game's traits.</param>
    /// <returns>Whether it has every included trait and no excluded one.</returns>
    bool Matches(GameTraits traits);

    /// <summary>Tells whether a game with the given traits has an excluded one.</summary>
    /// <param name="traits">The game's traits.</param>
    /// <returns>Whether it has to be left out.</returns>
    bool Excludes(GameTraits traits);

    /// <summary>Clears the choices, without raising <see cref="Changed"/>.</summary>
    void Reset();
}

/// <inheritdoc cref="ITraitFilter" />
internal sealed class TraitFilter : ObservableObject, ITraitFilter
{
    /// <summary>Initializes a new instance of the <see cref="TraitFilter"/> class.</summary>
    public TraitFilter()
    {
        Choices = [Choice(GameTraits.SinglePlayer, "Singleplayer"), Choice(GameTraits.Multiplayer, "Multiplayer"), Choice(GameTraits.CoOp, "Cooperative"), Choice(GameTraits.Adult, "Adult")];
    }

    /// <inheritdoc />
    public event Action? Changed;

    /// <inheritdoc />
    public IReadOnlyList<ITagChoice> Choices { get; }

    /// <inheritdoc />
    public GameTraits Included => Combine(x => x.IsIncluded);

    /// <inheritdoc />
    public GameTraits Excluded => Combine(x => x.IsExcluded);

    /// <inheritdoc />
    public int ChosenCount => Choices.Count(x => x.IsIncluded || x.IsExcluded);

    /// <inheritdoc />
    public string Summary => ChosenCount > 2
        ? $"{ChosenCount} Chosen"
        : string.Join(", ", Choices.Where(x => x.IsIncluded || x.IsExcluded).Select(x => x.IsIncluded ? x.Name : $"No {x.Name}"));

    /// <inheritdoc />
    public void Choose(GameTraits included, GameTraits excluded)
    {
        foreach (ITagChoice choice in Choices)
        {
            bool isExcluded = (excluded & (GameTraits)choice.Id) != GameTraits.None;
            choice.Set(!isExcluded && (included & (GameTraits)choice.Id) != GameTraits.None, isExcluded);
        }

        Count();
    }

    /// <inheritdoc />
    public bool Matches(GameTraits traits)
        => (traits & Included) == Included && !Excludes(traits);

    /// <inheritdoc />
    public bool Excludes(GameTraits traits)
        => (traits & Excluded) != GameTraits.None;

    /// <inheritdoc />
    public void Reset()
    {
        foreach (ITagChoice choice in Choices)
        {
            choice.Reset();
        }

        Count();
    }

    private ITagChoice Choice(GameTraits trait, string name)
    {
        TagChoice choice = new(new() { Id = (int)trait, Name = name });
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

    private GameTraits Combine(Func<ITagChoice, bool> isChosen)
        => Choices.Where(isChosen).Aggregate(GameTraits.None, (traits, x) => traits | (GameTraits)x.Id);
}
