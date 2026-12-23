namespace Markwardt.SteamCurator;

/// <summary>What a change does to the tree of descriptors.</summary>
internal enum TreeChangeKind
{
    /// <summary>Adds a descriptor.</summary>
    Add,

    /// <summary>Changes what a descriptor means, so that games are checked for it again.</summary>
    Redefine,

    /// <summary>Changes a name, leaving the meaning as it was.</summary>
    Rename,

    /// <summary>Takes a descriptor out.</summary>
    Remove,

    /// <summary>Folds a descriptor into another that means the same.</summary>
    Merge,

    /// <summary>Says which broader descriptor one is a finer kind of, or that it is of none.</summary>
    Link
}
