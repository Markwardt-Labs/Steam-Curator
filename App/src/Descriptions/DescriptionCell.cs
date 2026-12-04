namespace Markwardt.SteamCurator;

/// <summary>One cell of a table.</summary>
internal sealed record DescriptionCell
{
    /// <summary>Gets whether it heads its column or row.</summary>
    public required bool IsHeader { get; init; }

    /// <summary>Gets what is in it.</summary>
    public required IReadOnlyList<DescriptionBlock> Blocks { get; init; }
}
