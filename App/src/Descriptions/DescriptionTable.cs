namespace Markwardt.SteamCurator;

/// <summary>A table.</summary>
internal sealed record DescriptionTable : DescriptionBlock
{
    /// <summary>Gets the cells of each row.</summary>
    public required IReadOnlyList<IReadOnlyList<DescriptionCell>> Rows { get; init; }
}
