namespace Markwardt.SteamCurator;

/// <summary>A game installed on this computer, as Steam's manifest of it says.</summary>
internal sealed record InstalledGame
{
    /// <summary>Gets the Steam application id.</summary>
    public required uint AppId { get; init; }

    /// <summary>Gets the folder the game is installed in.</summary>
    public required string Path { get; init; }

    /// <summary>Gets the space the game takes on disk, in bytes, as Steam counted it.</summary>
    public long SizeOnDisk { get; init; }

    /// <summary>Gets where the game stands with an update.</summary>
    public InstallUpdate Update { get; init; }

    /// <summary>Gets the folder of the game's Proton prefix, or null if it has none.</summary>
    public string? PrefixPath { get; init; }

    /// <summary>Gets the size formatted for display, such as <c>9.6 GB</c>, or empty if Steam has not counted it.</summary>
    public string SizeText => SizeOnDisk.SizeText;

    /// <summary>Gets what there is to say of the installation: the size, and any update.</summary>
    public string Description => (SizeText, Update) switch
    {
        (_, InstallUpdate.Pending) => Join("update waiting"),
        (_, InstallUpdate.Running) => Join("updating"),
        (_, InstallUpdate.Paused) => Join("update paused"),
        _ => SizeText.Length > 0 ? $"Installed, {SizeText}" : "Installed"
    };

    private string Join(string update)
        => SizeText.Length > 0 ? $"Installed, {SizeText}, {update}" : $"Installed, {update}";
}
