namespace Markwardt.SteamCurator;

/// <summary>A bulleted or numbered list.</summary>
internal sealed record DescriptionList : DescriptionBlock
{
    /// <summary>Gets whether the items are numbered.</summary>
    public required bool IsOrdered { get; init; }

    /// <summary>Gets the parts of each item.</summary>
    public required IReadOnlyList<IReadOnlyList<DescriptionBlock>> Items { get; init; }
}
