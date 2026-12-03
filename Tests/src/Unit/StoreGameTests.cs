namespace Markwardt.SteamCurator.Tests;

public sealed class StoreGameTests
{
    [Fact]
    public void ManyNearlyPerfectReviewsOutrankAFewPerfectOnes()
        => Assert.True(Game(97, 10000).RatingScore > Game(100, 3).RatingScore);

    [Fact]
    public void UnreviewedGamesRankLast()
    {
        Assert.True(Game(null, 0).RatingScore < Game(0, 100).RatingScore);
        Assert.Equal("No reviews", Game(null, 0).RatingText);
    }

    private StoreGame Game(int? percent, int count)
        => new() { AppId = 1, Name = "A", ReviewPercent = percent, ReviewCount = count };
}
