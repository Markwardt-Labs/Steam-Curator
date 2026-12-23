namespace Markwardt.SteamCurator;

/// <summary>What games are placed by.</summary>
internal sealed record RankingInput
{
    /// <summary>Gets the tree of descriptors.</summary>
    public required DescriptorTree Tree { get; init; }

    /// <summary>Gets what every described game was found to be like, which also tells how rare each descriptor is.</summary>
    public required IReadOnlyDictionary<uint, GameDescription> Descriptions { get; init; }

    /// <summary>Gets the games to place.</summary>
    public required IReadOnlyList<RankingCandidate> Candidates { get; init; }

    /// <summary>Gets the games the suggestions are to be like.</summary>
    public IReadOnlyList<uint> Seeds { get; init; } = [];

    /// <summary>Gets what the user appraised games, by which games like them are placed.</summary>
    public IReadOnlyDictionary<uint, Appraisal> Appraisals { get; init; } = new Dictionary<uint, Appraisal>();

    /// <summary>Gets the store tags of each seed.</summary>
    public IReadOnlyList<IReadOnlyList<int>> SeedTags { get; init; } = [];

    /// <summary>Gets what the user wrote of games.</summary>
    public IReadOnlyList<GameNote> Notes { get; init; } = [];

    /// <summary>
    /// Gets what the appraised games most like each game were found to say of it, which is filled in as games are placed. It can
    /// be shared between placings of games by the same descriptions and appraisals, which spares finding it again.
    /// </summary>
    public IDictionary<uint, double> Neighbors { get; init; } = new Dictionary<uint, double>();

    /// <summary>Gets the games the suggestions are to be less like.</summary>
    public IReadOnlyList<uint> Rejected { get; init; } = [];

    /// <summary>Gets the descriptors the user wants more of.</summary>
    public IReadOnlyList<int> Favored { get; init; } = [];

    /// <summary>
    /// Gets whether games for adults only are as welcome as any, a seed being one or one being asked for. Otherwise they are
    /// placed far down.
    /// </summary>
    public bool IsAdultWelcome { get; init; }

    /// <summary>Gets how much the user set by hand that they like descriptors, which replaces what the notes say of them.</summary>
    public IReadOnlyDictionary<int, int> SetScores { get; init; } = new Dictionary<int, int>();
}
