namespace Markwardt.SteamCurator;

/// <summary>A descriptor the AI would add.</summary>
internal sealed record AddedDescriptor
{
    /// <summary>Gets its name.</summary>
    public required string Name { get; init; }

    /// <summary>Gets its meaning.</summary>
    public required string Definition { get; init; }

    /// <summary>Gets its branch.</summary>
    public required string Category { get; init; }

    /// <summary>Gets whether it is about sexual content.</summary>
    public bool IsSexual { get; init; }
}
