namespace Markwardt.SteamCurator;

/// <summary>Empty lines between two parts.</summary>
internal sealed record DescriptionBreak : DescriptionBlock
{
    /// <summary>Gets how many lines are left empty.</summary>
    public required int Lines { get; init; }
}
