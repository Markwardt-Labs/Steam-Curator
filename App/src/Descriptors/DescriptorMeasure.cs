namespace Markwardt.SteamCurator;

/// <summary>Reads how strongly games have descriptors and how alike they are by them.</summary>
internal interface IDescriptorMeasure
{
    /// <summary>Tells how much each descriptor says about a game, the more the fewer of the games checked for it have it.</summary>
    /// <param name="descriptions">What every described game was found to be like.</param>
    /// <param name="known">The descriptors there are.</param>
    /// <returns>The weight of each descriptor some game was checked for.</returns>
    Dictionary<int, double> Rarity(IEnumerable<GameDescription> descriptions, IReadOnlyDictionary<int, Descriptor> known);

    /// <summary>
    /// Gets how strongly a game has each descriptor there still is. It has a broader one at least as strongly as the finest of
    /// it that it has.
    /// </summary>
    /// <param name="description">What the game was found to be like, or null if it was not described.</param>
    /// <param name="known">The descriptors there are.</param>
    /// <returns>The strengths, leaving out what the game does not have.</returns>
    Dictionary<int, double> Has(GameDescription? description, IReadOnlyDictionary<int, Descriptor> known);

    /// <summary>Keeps what a game contains, leaving out how well it does it.</summary>
    /// <param name="has">The strengths of the game.</param>
    /// <param name="known">The descriptors there are.</param>
    /// <returns>The strengths of its content.</returns>
    Dictionary<int, double> Contents(IReadOnlyDictionary<int, double> has, IReadOnlyDictionary<int, Descriptor> known);

    /// <summary>Gets the share of what either of two games has that both have, weighed by rarity.</summary>
    /// <param name="first">The strengths of one.</param>
    /// <param name="second">The strengths of the other.</param>
    /// <param name="rarity">The weight of each descriptor.</param>
    /// <returns>From zero, for nothing in common, to one.</returns>
    double Likeness(IReadOnlyDictionary<int, double> first, IReadOnlyDictionary<int, double> second, IReadOnlyDictionary<int, double> rarity);
}

/// <inheritdoc />
internal sealed class DescriptorMeasure : IDescriptorMeasure
{
    // A common descriptor still says something, and one hardly any game has does not decide everything.
    private readonly double rarityFloor = 0.3;
    private readonly double rarityLimit = 4;

    // The strength from which a game counts as having a descriptor when its rarity is judged.
    private readonly double counted = 0.7;

    /// <inheritdoc />
    public Dictionary<int, double> Rarity(IEnumerable<GameDescription> descriptions, IReadOnlyDictionary<int, Descriptor> known)
    {
        // Among the games checked for a descriptor, so that one just added is not taken for rare.
        Dictionary<int, (int Had, int Checked)> counts = [];
        foreach (GameDescription description in descriptions)
        {
            Dictionary<int, double> has = Has(description, known);

            // A game checked for a finer kind of a thing was checked for the thing.
            HashSet<int> asked = [.. description.Ratings.Keys.Where(known.ContainsKey)];
            asked.UnionWith(asked.SelectMany(x => known.Ancestors(x)).ToList());
            foreach (int id in asked)
            {
                (int had, int seen) = counts.GetValueOrDefault(id);
                counts[id] = (had + (has.GetValueOrDefault(id) >= counted ? 1 : 0), seen + 1);
            }
        }

        return counts.ToDictionary(x => x.Key, x => Math.Clamp(Math.Log((x.Value.Checked + 1.0) / (x.Value.Had + 1.0)), rarityFloor, rarityLimit));
    }

    /// <inheritdoc />
    public Dictionary<int, double> Has(GameDescription? description, IReadOnlyDictionary<int, Descriptor> known)
    {
        Dictionary<int, double> has = (description?.Ratings.Keys ?? [])
            .Where(known.ContainsKey)
            .Select(x => (Id: x, Strength: description!.Strength(x)))
            .Where(x => x.Strength > 0)
            .ToDictionary(x => x.Id, x => x.Strength);
        foreach ((int id, double strength) in has.ToList())
        {
            foreach (int broader in known.Ancestors(id))
            {
                has[broader] = Math.Max(has.GetValueOrDefault(broader), strength);
            }
        }

        return has;
    }

    /// <inheritdoc />
    public Dictionary<int, double> Contents(IReadOnlyDictionary<int, double> has, IReadOnlyDictionary<int, Descriptor> known)
        => has.Where(x => known[x.Key].Kind == DescriptorKind.Content).ToDictionary();

    /// <inheritdoc />
    public double Likeness(IReadOnlyDictionary<int, double> first, IReadOnlyDictionary<int, double> second, IReadOnlyDictionary<int, double> rarity)
    {
        double both = 0;
        double either = 0;
        // Gone through one after the other rather than as a union, which would be built anew for every pair of games compared.
        foreach ((int id, double strength) in first)
        {
            double weight = rarity.GetValueOrDefault(id, rarityFloor);
            double one = Math.Min(1, strength);
            double other = Math.Min(1, second.GetValueOrDefault(id));
            both += weight * Math.Min(one, other);
            either += weight * Math.Max(one, other);
        }

        foreach ((int id, double strength) in second)
        {
            if (!first.ContainsKey(id))
            {
                either += rarity.GetValueOrDefault(id, rarityFloor) * Math.Min(1, strength);
            }
        }

        return either <= 0 ? 0 : both / either;
    }
}
