namespace Markwardt.SteamCurator.Tests;

public sealed class ReviewReceptionTests
{
    private readonly ReviewReception reception = new();

    [Fact]
    public void GamesRatedBelowFortyPercentLoseExponentiallyMore()
    {
        double Factor(int percent) => reception.Factor(new() { AppId = 1, Name = "Game", ReviewPercent = percent, ReviewCount = 100_000 });

        // Each ten points below forty costs a further factor of e on top of what the rating already costs.
        double atForty = Factor(40);
        double atThirty = Factor(30);
        double atTwenty = Factor(20);

        Assert.True(Factor(50) > atForty);
        Assert.True(atThirty < atForty * Math.Exp(-1) * 1.01);
        Assert.True(atTwenty < atThirty * Math.Exp(-1) * 1.01);
        Assert.True(atTwenty > 0);
    }

    [Fact]
    public void ARatingBelowFortyCountsInProportionToTheReviewsUntilSteamWouldNameIt()
    {
        double Factor(int percent, int reviews) => reception.Factor(new() { AppId = 1, Name = "Game", ReviewPercent = percent, ReviewCount = reviews });

        Assert.True(Factor(0, 14) < 0.01);
        Assert.True(Factor(0, 9) < 0.02);
        Assert.True(Factor(0, 9) < Factor(0, 10) * 2);
        Assert.True(Factor(0, 4) < 0.25);
        Assert.True(Factor(0, 1) > 1);
        Assert.All(Enumerable.Range(1, 14), reviews => Assert.True(Factor(0, reviews + 1) < Factor(0, reviews)));
    }
}
