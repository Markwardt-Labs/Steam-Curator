namespace Markwardt.SteamCurator;

/// <summary>A change the AI would make.</summary>
internal sealed record ProposedChange
{
    /// <summary>Gets what it does.</summary>
    public required TreeChangeKind Kind { get; init; }

    /// <summary>Gets the descriptor changed.</summary>
    public int Id { get; init; }

    /// <summary>Gets the descriptor merged into.</summary>
    public int IntoId { get; init; }

    /// <summary>Gets the name.</summary>
    public string? Name { get; init; }

    /// <summary>Gets the meaning.</summary>
    public string? Definition { get; init; }

    /// <summary>Gets the branch.</summary>
    public string? Category { get; init; }

    /// <summary>Gets whether an added descriptor is a judgment.</summary>
    public bool IsJudgment { get; init; }

    /// <summary>Gets whether an added descriptor is about sexual content.</summary>
    public bool IsSexual { get; init; }
}
