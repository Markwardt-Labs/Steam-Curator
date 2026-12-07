namespace Markwardt.SteamCurator;

/// <summary>Where an installed game stands with an update.</summary>
internal enum InstallUpdate
{
    /// <summary>Up to date, as far as Steam knows.</summary>
    None,

    /// <summary>Waiting to be updated.</summary>
    Pending,

    /// <summary>Being updated.</summary>
    Running,

    /// <summary>An update has been started and paused.</summary>
    Paused
}
