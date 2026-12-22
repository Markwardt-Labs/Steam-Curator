namespace Markwardt.SteamCurator;

/// <summary>The AI's answer to being asked for descriptors to add.</summary>
internal sealed record AddedAnswer
{
    /// <summary>Gets the descriptors.</summary>
    public AddedDescriptor[]? Added { get; init; }
}
