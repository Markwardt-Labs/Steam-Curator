namespace Markwardt.SteamCurator;

/// <summary>A custom tag as the filters offer it.</summary>
internal interface ICustomTagChoice
{
    /// <summary>Gets whether games must or must not have it.</summary>
    ITagChoice Choice { get; }

    /// <summary>Gets the command that asks for a new name.</summary>
    IRelayCommand RenameCommand { get; }

    /// <summary>Gets the command that asks to confirm deleting it.</summary>
    IRelayCommand DeleteCommand { get; }
}

/// <inheritdoc cref="ICustomTagChoice" />
/// <param name="choice">Whether games must or must not have it.</param>
/// <param name="rename">Asks for a new name.</param>
/// <param name="delete">Asks to confirm deleting it.</param>
internal sealed class CustomTagChoice(ITagChoice choice, Action rename, Action delete) : ICustomTagChoice
{
    /// <inheritdoc />
    public ITagChoice Choice => choice;

    /// <inheritdoc />
    public IRelayCommand RenameCommand { get; } = new RelayCommand(rename);

    /// <inheritdoc />
    public IRelayCommand DeleteCommand { get; } = new RelayCommand(delete);
}
