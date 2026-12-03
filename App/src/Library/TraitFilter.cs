namespace Markwardt.SteamCurator;

/// <summary>The choice of traits that listed games must and must not have.</summary>
internal interface ITraitFilter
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
internal sealed class TraitFilter : ITraitFilter
{
    /// <summary>Initializes a new instance of the <see cref="TraitFilter"/> class.</summary>
    public TraitFilter()
    {
        Choices = [Choice(GameTraits.SinglePlayer, "Single-player"), Choice(GameTraits.Multiplayer, "Multiplayer"), Choice(GameTraits.CoOp, "Co-op"), Choice(GameTraits.AdultOnly, "Adults only")];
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
    }

    private ITagChoice Choice(GameTraits trait, string name)
    {
        TagChoice choice = new(new() { Id = (int)trait, Name = name });
        choice.Changed += () => Changed?.Invoke();
        return choice;
    }

    private GameTraits Combine(Func<ITagChoice, bool> isChosen)
        => Choices.Where(isChosen).Aggregate(GameTraits.None, (traits, x) => traits | (GameTraits)x.Id);
}
