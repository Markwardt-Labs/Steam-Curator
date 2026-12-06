namespace Markwardt.SteamCurator;

/// <summary>How often games are among the games the store called similar to others.</summary>
internal sealed record SimilarFrequencies
{
    /// <summary>Gets how many lists of similar games were counted.</summary>
    public required int Lists { get; init; }

    /// <summary>Gets in how many of the lists each game is, by application id, without the games that are in none.</summary>
    public required IReadOnlyDictionary<uint, int> Games { get; init; }
}
