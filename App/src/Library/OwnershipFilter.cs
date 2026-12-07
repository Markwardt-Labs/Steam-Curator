namespace Markwardt.SteamCurator;

/// <summary>
/// Which games are shown by how they stand with the account and how the user tracks them: any of those included, and none of
/// those excluded.
/// </summary>
internal interface IOwnershipFilter : INotifyPropertyChanged
{
    /// <summary>Raised when the user changes a choice.</summary>
    event Action? Changed;

    /// <summary>Gets the choices offered, whose ids are <see cref="GameOwnership"/> values.</summary>
    IReadOnlyList<ITagChoice> Choices { get; }

    /// <summary>Gets those choices that are about how a game stands with the account.</summary>
    IReadOnlyList<ITagChoice> StatusChoices { get; }

    /// <summary>Gets those choices that are about how a game is tracked, or that it is dismissed instead.</summary>
    IReadOnlyList<ITagChoice> TrackingChoices { get; }

    /// <summary>Gets what games must have at least one of, or none for any game, and also all of those that are not released yet.</summary>
    GameOwnership Included { get; }

    /// <summary>Gets what games must not have any of.</summary>
    GameOwnership Excluded { get; }

    /// <summary>Gets how many choices are included or excluded.</summary>
    int ChosenCount { get; }

    /// <summary>Gets a short wording of what is chosen, or nothing.</summary>
    string Summary { get; }

    /// <summary>Gets a short wording of what is chosen among the status choices, or nothing.</summary>
    string StatusSummary { get; }

    /// <summary>Gets a short wording of what is chosen among the tracking choices, or nothing.</summary>
    string TrackingSummary { get; }

    /// <summary>Chooses these in place of what was chosen, without raising <see cref="Changed"/>.</summary>
    /// <param name="included">What games must have at least one of.</param>
    /// <param name="excluded">What games must not have. Exclusion wins over inclusion.</param>
    void Choose(GameOwnership included, GameOwnership excluded);

    /// <summary>Tells whether a game passes what is chosen.</summary>
    /// <param name="ownership">How the game belongs to the account.</param>
    /// <returns>Whether to show it.</returns>
    bool Matches(GameOwnership ownership);

    /// <summary>Unchooses everything, without raising <see cref="Changed"/>.</summary>
    void Reset();
}

/// <inheritdoc cref="IOwnershipFilter" />
internal sealed class OwnershipFilter : ObservableObject, IOwnershipFilter
{
    /// <summary>Initializes a new instance of the <see cref="OwnershipFilter"/> class.</summary>
    public OwnershipFilter()
    {
        StatusChoices = [Choice(GameOwnership.Owned, "Owned"), Choice(GameOwnership.Shared, "Shared"), Choice(GameOwnership.Installed, "Installed"), Choice(GameOwnership.Unreleased, "Unreleased")];
        TrackingChoices = [Choice(GameOwnership.Priority, "Priority"), Choice(GameOwnership.Tracked, "Tracked"), Choice(GameOwnership.Backburner, "Backburner"), Choice(GameOwnership.Dismissed, "Dismissed")];
        Choices = [.. StatusChoices, .. TrackingChoices];
    }

    /// <inheritdoc />
    public event Action? Changed;

    /// <inheritdoc />
    public IReadOnlyList<ITagChoice> Choices { get; }

    /// <inheritdoc />
    public IReadOnlyList<ITagChoice> StatusChoices { get; }

    /// <inheritdoc />
    public IReadOnlyList<ITagChoice> TrackingChoices { get; }

    /// <inheritdoc />
    public GameOwnership Included => Combine(x => x.IsIncluded);

    /// <inheritdoc />
    public GameOwnership Excluded => Combine(x => x.IsExcluded);

    /// <inheritdoc />
    public int ChosenCount => Choices.Count(x => x.IsIncluded || x.IsExcluded);

    /// <inheritdoc />
    public string Summary => Summarize(Choices);

    /// <inheritdoc />
    public string StatusSummary => Summarize(StatusChoices);

    /// <inheritdoc />
    public string TrackingSummary => Summarize(TrackingChoices);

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
    {
        // Being unreleased narrows what else is chosen, where all the others widen it.
        GameOwnership included = Included & ~GameOwnership.Unreleased;
        return (included == GameOwnership.None || (ownership & included) != GameOwnership.None)
            && (!Included.HasFlag(GameOwnership.Unreleased) || ownership.HasFlag(GameOwnership.Unreleased))
            && (ownership & Excluded) == GameOwnership.None;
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
        OnPropertyChanged(nameof(StatusSummary));
        OnPropertyChanged(nameof(TrackingSummary));
    }

    private string Summarize(IEnumerable<ITagChoice> choices)
        => string.Join(", ", choices.Where(x => x.IsIncluded || x.IsExcluded).Select(x => x.IsIncluded ? x.Name : $"No {x.Name}"));

    private GameOwnership Combine(Func<ITagChoice, bool> isChosen)
        => Choices.Where(isChosen).Aggregate(GameOwnership.None, (ownership, x) => ownership | (GameOwnership)x.Id);
}
