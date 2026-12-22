namespace Markwardt.SteamCurator;

/// <summary>What proposed changes would do to a descriptor.</summary>
internal enum DescriptorChange
{
    /// <summary>Nothing.</summary>
    None,

    /// <summary>It would be added.</summary>
    Added,

    /// <summary>Its name, meaning or branch would change.</summary>
    Changed,

    /// <summary>It would be taken out, or merged into another.</summary>
    Removed
}
