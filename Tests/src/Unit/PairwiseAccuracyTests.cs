namespace Markwardt.SteamCurator.Tests;

public sealed class PairwiseAccuracyTests
{
    [Theory]
    [InlineData(new double[] { 3, 2 }, new double[] { 1, 0 }, 1)]
    [InlineData(new double[] { 1, 0 }, new double[] { 3, 2 }, 0)]
    [InlineData(new double[] { 1, 1 }, new double[] { 1 }, 0.5)]
    [InlineData(new double[] { 2, 0 }, new double[] { 1 }, 0.5)]
    public void IsTheShareOfPairsWithTheWantedGameAbove(double[] wanted, double[] unwanted, double expected)
        => Assert.Equal(expected, new PairwiseAccuracy().Measure(wanted, unwanted));

    [Fact]
    public void SaysNothingWithoutGamesOfBothKinds()
        => Assert.True(double.IsNaN(new PairwiseAccuracy().Measure([1], [])));
}
