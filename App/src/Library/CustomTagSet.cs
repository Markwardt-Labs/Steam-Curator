namespace Markwardt.SteamCurator;

/// <summary>An account's custom tags and the games that have them.</summary>
internal sealed record CustomTagSet
{
    /// <summary>Gets the tags.</summary>
    public IReadOnlyList<CustomTag> Tags { get; init; } = [];

    /// <summary>Gets the ids of the tags of each game that has any, by application id.</summary>
    public IReadOnlyDictionary<uint, IReadOnlyList<int>> Games { get; init; } = new Dictionary<uint, IReadOnlyList<int>>();

    /// <summary>Gets the number the next tag is given, so that a deleted tag's is not reused.</summary>
    public int NextId { get; init; } = 1;

    /// <summary>Gets whether nothing is missing, as JSON can put a null wherever the types say there is none.</summary>
    public bool IsWhole => Tags is not null && Games is not null && Tags.All(x => x is { Name: not null }) && Games.Values.All(x => x is not null);
}
