namespace Markwardt.SteamCurator;

/// <summary>Asks the Steam client on this computer to do things with a game, through the links it handles.</summary>
internal interface ISteamLinks
{
    /// <summary>Asks Steam to do something. Steam is started if it is not running, and asks the user before it changes anything.</summary>
    /// <param name="action">What to do, which is not opening a folder.</param>
    /// <param name="appId">The game.</param>
    /// <returns>A task that completes when the link has been handed to Steam.</returns>
    /// <exception cref="SteamClientException">The link could not be opened.</exception>
    Task Run(SteamAction action, uint appId);

    /// <summary>Opens a folder in the file manager.</summary>
    /// <param name="path">The folder.</param>
    /// <returns>A task that completes when the folder has been handed over.</returns>
    /// <exception cref="SteamClientException">The folder does not exist or could not be opened.</exception>
    Task OpenFolder(string path);
}

/// <inheritdoc cref="ISteamLinks" />
/// <param name="opener">Opens the links and folders.</param>
internal sealed class SteamLinks(IUriOpener opener) : ISteamLinks
{
    /// <inheritdoc />
    public Task Run(SteamAction action, uint appId)
    {
        string? link = action switch
        {
            SteamAction.Play => $"run/{appId}",
            SteamAction.Install => $"install/{appId}",
            SteamAction.Uninstall => $"uninstall/{appId}",
            SteamAction.Verify => $"validate/{appId}",
            SteamAction.ShowInLibrary => $"nav/games/details/{appId}",
            SteamAction.ShowStore => $"store/{appId}",
            SteamAction.ShowCommunity => $"url/GameHub/{appId}",
            SteamAction.ShowProperties => $"gameproperties/{appId}",
            _ => null
        };

        if (link is null)
        {
            throw new ArgumentOutOfRangeException(nameof(action), action, "A folder is opened with OpenFolder.");
        }

        return opener.Open(string.Create(CultureInfo.InvariantCulture, $"steam://{link}"));
    }

    /// <inheritdoc />
    public Task OpenFolder(string path)
    {
        if (!Directory.Exists(path))
        {
            throw new SteamClientException("That folder is not there any more.");
        }

        return opener.Open(path);
    }
}
