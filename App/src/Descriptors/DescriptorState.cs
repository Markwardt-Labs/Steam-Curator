namespace Markwardt.SteamCurator;

/// <summary>Everything saved of the descriptors, but for what was read of games, which is only read when wanted.</summary>
internal sealed record DescriptorState
{
    /// <summary>Gets the tree of descriptors.</summary>
    public DescriptorTree Tree { get; init; } = new();

    /// <summary>Gets the trees that can be returned to, the one the last change was made to last.</summary>
    public IReadOnlyList<DescriptorTree> History { get; init; } = [];

    /// <summary>
    /// Gets the descriptors the AI may not change. They are kept apart from the trees, so that returning to an earlier one
    /// unlocks nothing.
    /// </summary>
    public IReadOnlyList<int> Locked { get; init; } = [];

    /// <summary>
    /// Gets how much the user set by hand that they like descriptors, from -100 to 100. Like the locks, they are kept apart
    /// from the trees.
    /// </summary>
    public IReadOnlyDictionary<int, int> SetScores { get; init; } = new Dictionary<int, int>();

    /// <summary>Gets how the user has set describing.</summary>
    public DescribingSettings Settings { get; init; } = new();

    /// <summary>Gets what games were found to be like.</summary>
    public IReadOnlyList<GameDescription> Descriptions { get; init; } = [];

    /// <summary>Gets what the user wrote of games.</summary>
    public IReadOnlyList<GameNote> Notes { get; init; } = [];

    /// <summary>Gets the games waiting to be described.</summary>
    public IReadOnlyList<QueuedGame> Queue { get; init; } = [];

    /// <summary>Gets the sets of picked seeds the tree has already been added to for.</summary>
    public IReadOnlyList<string> ExpandedSeeds { get; init; } = [];
}
