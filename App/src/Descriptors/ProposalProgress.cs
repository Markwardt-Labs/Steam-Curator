namespace Markwardt.SteamCurator;

/// <summary>What is being done toward suggesting changes to the tree.</summary>
internal enum ProposalStage
{
    /// <summary>The user's games are being read.</summary>
    Reading,

    /// <summary>The changes are being asked for.</summary>
    Suggesting,

    /// <summary>What was suggested is being tried on games.</summary>
    Checking
}

/// <summary>How far suggesting changes to the tree has got.</summary>
internal sealed record ProposalProgress
{
    /// <summary>Gets what is being done.</summary>
    public required ProposalStage Stage { get; init; }

    /// <summary>Gets how many games that is done with.</summary>
    public int Done { get; init; }

    /// <summary>Gets how many games there are to do it with, or zero where none are counted.</summary>
    public int Total { get; init; }
}
