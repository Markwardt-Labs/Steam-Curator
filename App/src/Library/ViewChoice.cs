namespace Markwardt.SteamCurator;

/// <summary>A view as the dropdown offers it.</summary>
internal interface IViewChoice
{
    /// <summary>Gets the view's name.</summary>
    string Name { get; }

    /// <summary>Gets whether it is the view that is selected.</summary>
    bool IsCurrent { get; }

    /// <summary>Gets the command that selects it and filters by it, also when it already is selected.</summary>
    IRelayCommand ChooseCommand { get; }
}

/// <inheritdoc cref="IViewChoice" />
/// <param name="name">The view's name.</param>
/// <param name="isCurrent">Whether it is the selected view.</param>
/// <param name="choose">Selects it.</param>
internal sealed class ViewChoice(string name, bool isCurrent, Action choose) : IViewChoice
{
    /// <inheritdoc />
    public string Name { get; } = name;

    /// <inheritdoc />
    public bool IsCurrent { get; } = isCurrent;

    /// <inheritdoc />
    public IRelayCommand ChooseCommand { get; } = new RelayCommand(choose);
}
