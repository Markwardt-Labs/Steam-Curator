namespace Markwardt.SteamCurator;

/// <summary>What can be asked of the Steam client on this computer, or of the files it keeps, about a game.</summary>
internal enum SteamAction
{
    /// <summary>Starts the game, or offers to install it.</summary>
    Play,

    /// <summary>Installs the game.</summary>
    Install,

    /// <summary>Asks whether to uninstall the game.</summary>
    Uninstall,

    /// <summary>Checks the game's files against Steam's.</summary>
    Verify,

    /// <summary>Shows the game in Steam's library.</summary>
    ShowInLibrary,

    /// <summary>Shows the game's store page in Steam.</summary>
    ShowStore,

    /// <summary>Shows the game's community hub in Steam.</summary>
    ShowCommunity,

    /// <summary>Shows the game's properties in Steam, where launch options are set.</summary>
    ShowProperties,

    /// <summary>Opens the folder the game is installed in.</summary>
    OpenFolder,

    /// <summary>Opens the folder of the game's Proton prefix, where its saves and settings are kept under Linux.</summary>
    OpenPrefix
}
