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
    public string SizeText
    {
        get
        {
            if (SizeOnDisk <= 0)
            {
                return string.Empty;
            }

            string[] units = ["B", "KB", "MB", "GB", "TB"];
            double size = SizeOnDisk;
            int unit = 0;
            while (size >= 1024 && unit < units.Length - 1)
            {
                size /= 1024;
                unit++;
            }

            // Whole numbers where there is no use in more digits than three.
            return string.Create(CultureInfo.InvariantCulture, $"{(size < 10 && unit > 0 ? size.ToString("0.0", CultureInfo.InvariantCulture) : size.ToString("0", CultureInfo.InvariantCulture))} {units[unit]}");
        }
    }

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
