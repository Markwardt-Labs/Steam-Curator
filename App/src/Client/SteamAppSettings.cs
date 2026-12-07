namespace Markwardt.SteamCurator;

/// <summary>What the user has set in Steam for one game, as its files on this computer say.</summary>
internal sealed record SteamAppSettings
{
    /// <summary>Gets the launch options, or null for none.</summary>
    public string? LaunchOptions { get; init; }

    /// <summary>Gets the name of the compatibility tool, such as a Proton version, or null if none is chosen.</summary>
    public string? CompatTool { get; init; }
}
