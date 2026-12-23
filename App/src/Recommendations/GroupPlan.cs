namespace Markwardt.SteamCurator;

/// <summary>What one seed group is to be run with.</summary>
internal sealed record GroupPlan
{
    /// <summary>Gets the place of the group, the first being one.</summary>
    public int Number { get; init; } = 1;

    /// <summary>Gets the games that are always drawn from, whatever their appraisal and whatever the filters say.</summary>
    public IReadOnlyList<IGameEntry> Added { get; init; } = [];

    /// <summary>Gets how many games are drawn on top of the added ones.</summary>
    public int Draws { get; init; }

    /// <summary>Gets the descriptors the user wants more of, which raise the games that have them.</summary>
    public IReadOnlyList<int> Favored { get; init; } = [];

    /// <summary>Gets the games the suggestions are to be less like, which are never suggested themselves.</summary>
    public IReadOnlyList<IGameEntry> Rejected { get; init; } = [];

    /// <summary>Gets what both the games drawn and those suggested are filtered by, the filters of every group included.</summary>
    public GameFilter Filter { get; init; } = new();
}
