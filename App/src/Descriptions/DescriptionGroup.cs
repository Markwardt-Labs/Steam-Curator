namespace Markwardt.SteamCurator;

/// <summary>Parts that belong together.</summary>
internal sealed record DescriptionGroup : DescriptionBlock
{
    /// <summary>Gets what sets them off.</summary>
    public required DescriptionGroupKind Kind { get; init; }

    /// <summary>Gets the parts.</summary>
    public required IReadOnlyList<DescriptionBlock> Blocks { get; init; }

    /// <summary>Gets whom a quote is of, if it says.</summary>
    public string? Author { get; init; }
}
