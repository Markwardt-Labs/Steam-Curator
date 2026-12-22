namespace Markwardt.SteamCurator;

/// <summary>How central a descriptor is to a game that has been checked for it.</summary>
internal enum DescriptorLevel
{
    /// <summary>Checked, but nothing read says either way.</summary>
    Unknown,

    /// <summary>The game does not have it.</summary>
    Absent,

    /// <summary>Brief or minor.</summary>
    Incidental,

    /// <summary>A significant, recurring part.</summary>
    Prominent,

    /// <summary>The game is built around it.</summary>
    Core
}
