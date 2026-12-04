namespace Markwardt.SteamCurator;

/// <summary>An item of a game's menu of custom tags.</summary>
internal interface ICustomTagToggle
{
    /// <summary>Gets what the item reads.</summary>
    string Name { get; }

    /// <summary>Gets whether the game has the tag.</summary>
    bool IsChecked { get; }

    /// <summary>Gets the command that does what the item says.</summary>
    IAsyncRelayCommand ToggleCommand { get; }
}

/// <inheritdoc cref="ICustomTagToggle" />
/// <param name="name">What the item reads.</param>
/// <param name="isChecked">Whether the game has the tag.</param>
/// <param name="toggle">What choosing the item does.</param>
internal sealed class CustomTagToggle(string name, bool isChecked, Func<Task> toggle) : ICustomTagToggle
{
    /// <inheritdoc />
    public string Name => name;

    /// <inheritdoc />
    public bool IsChecked => isChecked;

    /// <inheritdoc />
    public IAsyncRelayCommand ToggleCommand { get; } = new AsyncRelayCommand(toggle);
}
