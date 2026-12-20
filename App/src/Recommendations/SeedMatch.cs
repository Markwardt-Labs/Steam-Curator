namespace Markwardt.SteamCurator;

/// <summary>A game found by searching for one to add to the seeds or to remove from them.</summary>
internal interface ISeedMatch
{
    /// <summary>Gets the Steam application id.</summary>
    uint AppId { get; }

    /// <summary>Gets the game's name.</summary>
    string Name { get; }

    /// <summary>Gets whether the game is among the added games.</summary>
    bool IsAdded { get; }

    /// <summary>Gets whether the game is among the removed games.</summary>
    bool IsRemoved { get; }

    /// <summary>Gets the command that adds the game, which takes it off the removed games.</summary>
    IRelayCommand AddCommand { get; }

    /// <summary>Gets the command that removes the game, which takes it off the added games.</summary>
    IRelayCommand RemoveCommand { get; }
}

/// <inheritdoc cref="ISeedMatch" />
internal sealed class SeedMatch : ISeedMatch
{
    /// <summary>Initializes a new instance of the <see cref="SeedMatch"/> class.</summary>
    /// <param name="appId">The Steam application id.</param>
    /// <param name="name">The game's name.</param>
    /// <param name="isAdded">Whether the game is among the added games.</param>
    /// <param name="isRemoved">Whether the game is among the removed games.</param>
    /// <param name="add">Adds the game.</param>
    /// <param name="remove">Removes the game.</param>
    public SeedMatch(uint appId, string name, bool isAdded, bool isRemoved, Action add, Action remove)
    {
        AppId = appId;
        Name = name;
        IsAdded = isAdded;
        IsRemoved = isRemoved;
        AddCommand = new RelayCommand(add, () => !IsAdded);
        RemoveCommand = new RelayCommand(remove, () => !IsRemoved);
    }

    /// <inheritdoc />
    public uint AppId { get; }

    /// <inheritdoc />
    public string Name { get; }

    /// <inheritdoc />
    public bool IsAdded { get; }

    /// <inheritdoc />
    public bool IsRemoved { get; }

    /// <inheritdoc />
    public IRelayCommand AddCommand { get; }

    /// <inheritdoc />
    public IRelayCommand RemoveCommand { get; }
}
