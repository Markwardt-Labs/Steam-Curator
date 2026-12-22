namespace Markwardt.SteamCurator;

/// <summary>A descriptor as the taste screen lists it.</summary>
internal sealed record DescriptorLine
{
    /// <summary>Gets its name.</summary>
    public required string Name { get; init; }

    /// <summary>Gets what a game must have for it to apply.</summary>
    public required string Definition { get; init; }

    /// <summary>Gets how many games have it, and whether it is a judgment.</summary>
    public required string Detail { get; init; }
}
