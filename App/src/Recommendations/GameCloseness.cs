namespace Markwardt.SteamCurator;

/// <summary>Tells whether two games are similar enough for one to be drawn because of the other.</summary>
internal interface IGameCloseness
{
    /// <summary>Compares two games by their descriptors, or by their store tags if either has not been described.</summary>
    /// <param name="first">One game.</param>
    /// <param name="second">The other.</param>
    /// <returns>How close they are, one or more being very similar.</returns>
    double Between(IGameEntry first, IGameEntry second);

    /// <summary>Tells how much a game has of some descriptors.</summary>
    /// <param name="game">The game.</param>
    /// <param name="descriptors">Their numbers.</param>
    /// <returns>The strengths added up, or zero for a game not described.</returns>
    double Has(IGameEntry game, IReadOnlyList<int> descriptors);
}

/// <inheritdoc />
internal sealed class GameCloseness : IGameCloseness
{
    // The likeness from which games are very similar. By descriptors, one pair in ten of the games a user loves reaches it.
    private readonly double describedBar = 0.25;
    private readonly double taggedBar = 0.4;

    private readonly DescriptorMeasure measure = new();
    private readonly ITasteProfile profile;
    private readonly Dictionary<int, Descriptor> known;
    private readonly Dictionary<int, double> rarity;
    private readonly IReadOnlyDictionary<uint, GameDescription> descriptions;
    private readonly Dictionary<uint, Dictionary<int, double>> contents = [];

    /// <summary>Initializes a new instance of the <see cref="GameCloseness"/> class.</summary>
    /// <param name="tree">The descriptors there are.</param>
    /// <param name="descriptions">What every described game was found to be like.</param>
    /// <param name="profile">Compares games by their tags.</param>
    public GameCloseness(DescriptorTree tree, IReadOnlyDictionary<uint, GameDescription> descriptions, ITasteProfile profile)
    {
        this.profile = profile;
        this.descriptions = descriptions;
        known = tree.Descriptors.ToDictionary(x => x.Id);
        rarity = measure.Rarity(descriptions.Values, known);
    }

    /// <inheritdoc />
    public double Between(IGameEntry first, IGameEntry second)
    {
        Dictionary<int, double> one = Contents(first.AppId);
        Dictionary<int, double> other = Contents(second.AppId);
        return one.Count > 0 && other.Count > 0
            ? measure.Likeness(one, other, rarity) / describedBar
            : profile.Likeness(first.Info?.TagIds ?? [], second.Info?.TagIds ?? []) / taggedBar;
    }

    /// <inheritdoc />
    public double Has(IGameEntry game, IReadOnlyList<int> descriptors)
    {
        Dictionary<int, double> has = measure.Has(this.descriptions.GetValueOrDefault(game.AppId), known);
        return descriptors.Sum(x => has.GetValueOrDefault(x));
    }

    private Dictionary<int, double> Contents(uint appId)
    {
        if (!contents.TryGetValue(appId, out Dictionary<int, double>? found))
        {
            found = measure.Contents(measure.Has(descriptions.GetValueOrDefault(appId), known), known);
            contents.Add(appId, found);
        }

        return found;
    }
}
