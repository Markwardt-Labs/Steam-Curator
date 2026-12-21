namespace Markwardt.SteamCurator;

/// <summary>A view as the dropdown offers it.</summary>
internal interface IViewChoice
{
    /// <summary>Gets the view's name.</summary>
    string Name { get; }

    /// <summary>Gets whether it is the view that is selected.</summary>
    bool IsCurrent { get; }

    /// <summary>Gets whether it is the default view, which is selected when the app starts.</summary>
    bool IsStart { get; }

    /// <summary>Gets the command that selects it and filters by it, also when it already is selected.</summary>
    IRelayCommand ChooseCommand { get; }
}

/// <inheritdoc cref="IViewChoice" />
/// <param name="name">The view's name.</param>
/// <param name="isCurrent">Whether it is the selected view.</param>
/// <param name="isStart">Whether it is the default view.</param>
/// <param name="choose">Selects it.</param>
internal sealed class ViewChoice(string name, bool isCurrent, bool isStart, Action choose) : IViewChoice
{
    /// <inheritdoc />
    public string Name { get; } = name;

    /// <inheritdoc />
    public bool IsCurrent { get; } = isCurrent;

    /// <inheritdoc />
    public bool IsStart { get; } = isStart;

    /// <inheritdoc />
    public IRelayCommand ChooseCommand { get; } = new RelayCommand(choose);
}
