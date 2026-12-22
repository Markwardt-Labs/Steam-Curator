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

    /// <summary>Puts a descriptor under another branch.</summary>
    Move,

    /// <summary>Takes a descriptor out.</summary>
    Remove,

    /// <summary>Folds a descriptor into another that means the same.</summary>
    Merge
}
