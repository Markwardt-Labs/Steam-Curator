namespace Markwardt.SteamCurator;

/// <summary>Demotes games that are like those the user wants suggestions to be less like.</summary>
internal interface ILessLikeness
{
    /// <summary>
    /// Finds what sets each rejected game apart from those that are wanted, and gives what a game keeps of its score for how
    /// much of that it has.
    /// </summary>
    /// <param name="rejected">What each rejected game has, by its number, with how strongly.</param>
    /// <param name="kept">The same of each game the suggestions are to be like.</param>
    /// <param name="rarity">How much each number says, the rarer the more.</param>
    /// <returns>Gives, for what a game has, the share of its score it keeps.</returns>
    Func<IReadOnlyDictionary<int, double>, double> Against(
        IReadOnlyList<IReadOnlyDictionary<int, double>> rejected,
        IReadOnlyList<IReadOnlyDictionary<int, double>> kept,
        IReadOnlyDictionary<int, double> rarity);
}

/// <inheritdoc />
internal sealed class LessLikeness : ILessLikeness
{
    // The most that being all that sets one rejected game apart takes from a score, and the least left after any number of them.
    private readonly double share = 0.7;
    private readonly double floor = 0.1;

    // A rejected game little set apart from the wanted ones demotes less, so that a trifle it alone has does not count in full.
    private readonly double leastApart = 0.3;

    /// <inheritdoc />
    public Func<IReadOnlyDictionary<int, double>, double> Against(
        IReadOnlyList<IReadOnlyDictionary<int, double>> rejected,
        IReadOnlyList<IReadOnlyDictionary<int, double>> kept,
        IReadOnlyDictionary<int, double> rarity)
    {
        double Usual(int id)
            => kept.Count == 0 ? 0 : kept.Average(x => Math.Min(1, x.GetValueOrDefault(id)));

        List<(List<(int Id, double Strength, double Weight)> Apart, double Whole)> marks = rejected
            .Select(x =>
            {
                List<(int Id, double Strength, double Weight)> apart = x
                    .Select(y => (y.Key, Strength: Math.Min(1, y.Value), Weight: rarity.GetValueOrDefault(y.Key, 1) * Math.Min(1, y.Value) * (1 - Usual(y.Key))))
                    .Where(y => y.Weight > 0)
                    .ToList();
                double all = x.Sum(y => rarity.GetValueOrDefault(y.Key, 1) * Math.Min(1, y.Value));
                return (apart, Math.Max(apart.Sum(y => y.Weight), leastApart * all));
            })
            .Where(x => x.Item2 > 0)
            .ToList();

        return has => Math.Max(floor, marks.Aggregate(1.0, (left, mark) =>
        {
            double alike = mark.Apart.Sum(x => x.Weight * Math.Min(1, has.GetValueOrDefault(x.Id) / x.Strength)) / mark.Whole;
            return left * (1 - (share * alike * alike));
        }));
    }
}
