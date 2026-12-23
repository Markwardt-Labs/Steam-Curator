namespace Markwardt.SteamCurator;

/// <summary>One thing in a list the user picked.</summary>
internal interface IPickedItem
{
    /// <summary>Gets its number: a game's Steam application id, or a descriptor's number.</summary>
    uint Id { get; }

    /// <summary>Gets its name.</summary>
    string Name { get; }

    /// <summary>Gets the command that takes it back out of the list it is in.</summary>
    IRelayCommand ForgetCommand { get; }
}

/// <inheritdoc cref="IPickedItem" />
internal sealed class PickedItem : IPickedItem
{
    /// <summary>Initializes a new instance of the <see cref="PickedItem"/> class.</summary>
    /// <param name="id">Its number.</param>
    /// <param name="name">Its name.</param>
    /// <param name="forget">Takes it out of its list.</param>
    public PickedItem(uint id, string name, Action forget)
    {
        Id = id;
        Name = name;
        ForgetCommand = new RelayCommand(forget);
    }

    /// <inheritdoc />
    public uint Id { get; }

    /// <inheritdoc />
    public string Name { get; }

    /// <inheritdoc />
    public IRelayCommand ForgetCommand { get; }
}
