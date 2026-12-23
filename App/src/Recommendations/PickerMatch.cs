namespace Markwardt.SteamCurator;

/// <summary>A thing found by searching for one to pick.</summary>
internal interface IPickerMatch
{
    /// <summary>Gets its number.</summary>
    uint Id { get; }

    /// <summary>Gets its name.</summary>
    string Name { get; }

    /// <summary>Gets whether it is in the list already.</summary>
    bool IsChosen { get; }

    /// <summary>Gets the command that puts it in the list.</summary>
    IRelayCommand ChooseCommand { get; }
}

/// <inheritdoc cref="IPickerMatch" />
internal sealed class PickerMatch : IPickerMatch
{
    /// <summary>Initializes a new instance of the <see cref="PickerMatch"/> class.</summary>
    /// <param name="id">Its number.</param>
    /// <param name="name">Its name.</param>
    /// <param name="isChosen">Whether it is in the list already.</param>
    /// <param name="choose">Puts it in the list.</param>
    public PickerMatch(uint id, string name, bool isChosen, Action choose)
    {
        Id = id;
        Name = name;
        IsChosen = isChosen;
        ChooseCommand = new RelayCommand(choose, () => !IsChosen);
    }

    /// <inheritdoc />
    public uint Id { get; }

    /// <inheritdoc />
    public string Name { get; }

    /// <inheritdoc />
    public bool IsChosen { get; }

    /// <inheritdoc />
    public IRelayCommand ChooseCommand { get; }
}
