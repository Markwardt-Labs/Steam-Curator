namespace Markwardt.SteamCurator;

/// <summary>How a descriptor that would be added or redefined fared when some games were checked for it.</summary>
internal sealed record DescriptorTrial
{
    /// <summary>Gets how many of the games it is a significant part of.</summary>
    public required int Fits { get; init; }

    /// <summary>Gets how many games were checked.</summary>
    public required int Checked { get; init; }

    /// <summary>Gets how many of those it fits the user wants.</summary>
    public int Wanted { get; init; }

    /// <summary>Gets how many of those it fits the user does not want.</summary>
    public int Unwanted { get; init; }

    /// <summary>Gets the name of another descriptor found on nearly the same games, or null.</summary>
    public string? Alike { get; init; }
}
