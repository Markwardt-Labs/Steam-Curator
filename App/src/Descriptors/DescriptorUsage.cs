namespace Markwardt.SteamCurator;

/// <summary>How many of the described games have a descriptor, which says how well it tells them apart.</summary>
internal sealed record DescriptorUsage
{
    /// <summary>Gets how many games it is a significant part of.</summary>
    public required int Fits { get; init; }

    /// <summary>Gets how many games were checked for it.</summary>
    public required int Checked { get; init; }

    /// <summary>Gets how many of those it fits the user wants.</summary>
    public int Wanted { get; init; }

    /// <summary>Gets how many of those it fits the user does not want.</summary>
    public int Unwanted { get; init; }
}
