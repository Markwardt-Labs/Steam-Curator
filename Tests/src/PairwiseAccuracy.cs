namespace Markwardt.SteamCurator.Tests;

/// <summary>Measures how well scores tell wanted games from unwanted ones.</summary>
internal sealed class PairwiseAccuracy
{
    /// <summary>Gets how often a wanted game scores above an unwanted one, over every pair of one and the other.</summary>
    /// <param name="wanted">The scores of the wanted games.</param>
    /// <param name="unwanted">The scores of the unwanted games.</param>
    /// <returns>From 0 to 1, a tie counting half, which is also what scores that tell nothing come to. NaN without both.</returns>
    public double Measure(IReadOnlyCollection<double> wanted, IReadOnlyCollection<double> unwanted)
        => wanted.Count == 0 || unwanted.Count == 0
            ? double.NaN
            : wanted.Sum(high => unwanted.Sum(low => high > low ? 1 : high < low ? 0 : 0.5)) / (wanted.Count * (double)unwanted.Count);
}
