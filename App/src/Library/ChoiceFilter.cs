namespace Markwardt.SteamCurator;

/// <summary>A part of the filtering whose choice is one value, with shortcuts to common ones.</summary>
/// <typeparam name="TValue">What is chosen.</typeparam>
internal interface IChoiceFilter<TValue> : INotifyPropertyChanged
{
    /// <summary>Raised when the user changes the choice.</summary>
    event Action? Changed;

    /// <summary>Gets what is chosen.</summary>
    TValue Value { get; }

    /// <summary>Gets whether anything is filtered by.</summary>
    bool IsActive { get; }

    /// <summary>Gets a few words for what is chosen, or empty.</summary>
    string Summary { get; }

    /// <summary>Gets the shortcuts to common choices.</summary>
    IReadOnlyList<IFilterShortcut> Shortcuts { get; }

    /// <summary>Chooses a value in place of what was chosen, without raising <see cref="Changed"/>.</summary>
    /// <param name="value">The value.</param>
    void Choose(TValue value);

    /// <summary>Unchooses everything, without raising <see cref="Changed"/>.</summary>
    void Reset();
}

/// <inheritdoc cref="IChoiceFilter{TValue}" />
internal abstract class ChoiceFilter<TValue> : ObservableObject, IChoiceFilter<TValue>
    where TValue : class
{
    private readonly TValue none;
    private readonly List<IFilterShortcut> shortcuts = [];

    /// <summary>Initializes a new instance of the <see cref="ChoiceFilter{TValue}"/> class.</summary>
    /// <param name="none">The value that filters by nothing, chosen to begin with.</param>
    protected ChoiceFilter(TValue none)
    {
        this.none = none;
        Value = none;
    }

    /// <inheritdoc />
    public event Action? Changed;

    /// <inheritdoc />
    public TValue Value { get; private set; }

    /// <inheritdoc />
    public bool IsActive => !Value.Equals(none);

    /// <inheritdoc />
    public abstract string Summary { get; }

    /// <inheritdoc />
    public IReadOnlyList<IFilterShortcut> Shortcuts => shortcuts;

    /// <inheritdoc />
    public void Choose(TValue value)
    {
        Value = value;
        OnChosen();
        Announce();
    }

    /// <inheritdoc />
    public void Reset()
        => Choose(none);

    /// <summary>Takes a value the user entered in a control, which keeps showing it as it was entered.</summary>
    /// <param name="value">The value.</param>
    protected void Enter(TValue value)
    {
        bool isChanged = !value.Equals(Value);
        Value = value;
        Announce();
        if (isChanged)
        {
            Changed?.Invoke();
        }
    }

    /// <summary>Adds a shortcut.</summary>
    /// <param name="label">The text of its button.</param>
    /// <param name="isChosen">Tells whether a value has what it chooses.</param>
    /// <param name="toggle">Gives the value after pressing it.</param>
    protected void Offer(string label, Func<TValue, bool> isChosen, Func<TValue, TValue> toggle)
        => shortcuts.Add(new FilterShortcut(
            label,
            () => isChosen(Value),
            () =>
            {
                Choose(toggle(Value));
                Changed?.Invoke();
            }));

    /// <summary>Called when a value is chosen other than by entering it, so that controls show it anew.</summary>
    protected virtual void OnChosen()
    {
    }

    private void Announce()
    {
        // Every property follows from the value.
        OnPropertyChanged(string.Empty);
        foreach (IFilterShortcut shortcut in shortcuts)
        {
            shortcut.Refresh();
        }
    }
}
