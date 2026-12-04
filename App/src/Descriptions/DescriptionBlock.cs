namespace Markwardt.SteamCurator;

/// <summary>One part of a formatted description, laid out below the one before it.</summary>
internal abstract record DescriptionBlock
{
    /// <summary>Gets whether the part is centered rather than starting at the left.</summary>
    public bool IsCentered { get; init; }
}
