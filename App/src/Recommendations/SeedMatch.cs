namespace Markwardt.SteamCurator;

/// <summary>A game found by searching for one to pick.</summary>
internal interface ISeedMatch
{
    /// <summary>Gets the Steam application id.</summary>
    uint AppId { get; }

    /// <summary>Gets the game's name.</summary>
    string Name { get; }

    /// <summary>Gets whether the game is in the list already.</summary>
    bool IsChosen { get; }

    /// <summary>Gets the command that puts the game in the list.</summary>
    IRelayCommand ChooseCommand { get; }
}

/// <inheritdoc cref="ISeedMatch" />
internal sealed class SeedMatch : ISeedMatch
{
    /// <summary>Initializes a new instance of the <see cref="SeedMatch"/> class.</summary>
    /// <param name="appId">The Steam application id.</param>
    /// <param name="name">The game's name.</param>
    /// <param name="isChosen">Whether the game is in the list already.</param>
    /// <param name="choose">Puts it in the list.</param>
    public SeedMatch(uint appId, string name, bool isChosen, Action choose)
    {
        AppId = appId;
        Name = name;
        IsChosen = isChosen;
        ChooseCommand = new RelayCommand(choose, () => !IsChosen);
    }

    /// <inheritdoc />
    public uint AppId { get; }

    /// <inheritdoc />
    public string Name { get; }

    /// <inheritdoc />
    public bool IsChosen { get; }

    /// <inheritdoc />
    public IRelayCommand ChooseCommand { get; }
}
