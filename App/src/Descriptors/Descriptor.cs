namespace Markwardt.SteamCurator;

/// <summary>One fine-grained thing games are described by.</summary>
internal sealed record Descriptor
{
    /// <summary>Gets the number that stands for it, which is never given to another.</summary>
    public required int Id { get; init; }

    /// <summary>Gets its short name.</summary>
    public required string Name { get; init; }

    /// <summary>Gets what a game must have for it to apply.</summary>
    public required string Definition { get; init; }

    /// <summary>Gets the branch of the tree it is under, from the root, with a slash between the levels.</summary>
    public required string Category { get; init; }

    /// <summary>Gets what sort of thing it says.</summary>
    public DescriptorKind Kind { get; init; }

    /// <summary>Gets whether it is about sexual content.</summary>
    public bool IsSexual { get; init; }

    /// <summary>Gets how often its meaning has changed. Games checked against an earlier meaning are outdated.</summary>
    public int Revision { get; init; } = 1;
}
