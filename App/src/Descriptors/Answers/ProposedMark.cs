namespace Markwardt.SteamCurator;

/// <summary>One thing the AI read in a note.</summary>
internal sealed record ProposedMark
{
    /// <summary>Gets the descriptor that says it, or zero.</summary>
    public int Id { get; init; }

    /// <summary>Gets whether the user likes it.</summary>
    public required bool Liked { get; init; }

    /// <summary>Gets the name of a new descriptor.</summary>
    public string? Name { get; init; }

    /// <summary>Gets the meaning of a new descriptor.</summary>
    public string? Definition { get; init; }

    /// <summary>Gets whether a new descriptor is a judgment.</summary>
    public bool IsJudgment { get; init; }

    /// <summary>Gets whether a new descriptor is about sexual content.</summary>
    public bool IsSexual { get; init; }

    /// <summary>Gets the name of the broader descriptor this is a finer kind of, or nothing.</summary>
    public string? Broader { get; init; }
}
