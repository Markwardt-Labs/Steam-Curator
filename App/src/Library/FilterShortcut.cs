namespace Markwardt.SteamCurator;

/// <summary>A button that chooses a common value of a filter, and unchooses it when pressed again.</summary>
internal interface IFilterShortcut : INotifyPropertyChanged
{
    /// <summary>Gets the text of the button.</summary>
    string Label { get; }

    /// <summary>Gets whether what it chooses is chosen.</summary>
    bool IsChosen { get; }

    /// <summary>Gets the command that chooses or unchooses it.</summary>
    IRelayCommand ToggleCommand { get; }

    /// <summary>Notes that the filter's value has changed.</summary>
    void Refresh();
}

/// <inheritdoc cref="IFilterShortcut" />
internal sealed class FilterShortcut : ObservableObject, IFilterShortcut
{
    private readonly Func<bool> isChosen;

    /// <summary>Initializes a new instance of the <see cref="FilterShortcut"/> class.</summary>
    /// <param name="label">The text of the button.</param>
    /// <param name="isChosen">Tells whether what it chooses is chosen.</param>
    /// <param name="toggle">Chooses or unchooses it.</param>
    public FilterShortcut(string label, Func<bool> isChosen, Action toggle)
    {
        Label = label;
        this.isChosen = isChosen;
        ToggleCommand = new RelayCommand(toggle);
    }

    /// <inheritdoc />
    public string Label { get; }

    /// <inheritdoc />
    public bool IsChosen => isChosen();

    /// <inheritdoc />
    public IRelayCommand ToggleCommand { get; }

    /// <inheritdoc />
    public void Refresh()
        => OnPropertyChanged(nameof(IsChosen));
}
