namespace Markwardt.SteamCurator;

/// <summary>A descriptor the user picked for a seed, with the name it is listed by.</summary>
internal sealed record NamedDescriptor
{
    /// <summary>Gets the descriptor's number.</summary>
    public required int Id { get; init; }

    /// <summary>Gets the descriptor's name.</summary>
    public required string Name { get; init; }
}
