namespace Markwardt.SteamCurator;

/// <summary>A game the user added to the seeds or removed from them.</summary>
internal interface ISeedGame
{
    /// <summary>Gets the Steam application id.</summary>
    uint AppId { get; }

    /// <summary>Gets the game's name.</summary>
    string Name { get; }

    /// <summary>Gets the command that takes the game back out of the list it is in.</summary>
    IRelayCommand ForgetCommand { get; }
}

/// <inheritdoc cref="ISeedGame" />
internal sealed class SeedGame : ISeedGame
{
    /// <summary>Initializes a new instance of the <see cref="SeedGame"/> class.</summary>
    /// <param name="appId">The Steam application id.</param>
    /// <param name="name">The game's name.</param>
    /// <param name="forget">Takes the game out of its list.</param>
    public SeedGame(uint appId, string name, Action forget)
    {
        AppId = appId;
        Name = name;
        ForgetCommand = new RelayCommand(forget);
    }

    /// <inheritdoc />
    public uint AppId { get; }

    /// <inheritdoc />
    public string Name { get; }

    /// <inheritdoc />
    public IRelayCommand ForgetCommand { get; }
}
