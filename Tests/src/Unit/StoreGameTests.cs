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

    [Fact]
    public void ReadingTheSameAgainIsNotAChange()
    {
        StoreGame first = Game(90, 10) with { TagIds = [1, 2] };
        StoreGame second = Game(90, 10) with { TagIds = new List<int> { 1, 2 } };

        Assert.Equal(first, second);
        Assert.Equal(first.GetHashCode(), second.GetHashCode());
    }

    [Theory]
    [InlineData(50, "$10", 50)]
    [InlineData(0, "$10", 0)]
    [InlineData(50, null, 0)]
    public void TheDiscountIsWhatIsTakenOffAndNoneForAGameNotOnSale(int percent, string? original, int expected)
    {
        StoreGame game = Game(90, 10) with { DiscountPercent = percent, OriginalPriceText = original };

        Assert.Equal(expected, game.Discount);
    }

    // So that a property added later cannot be left out of the comparison unnoticed.
    [Fact]
    public void EveryPropertyThatCanBeSetIsCompared()
    {
        Dictionary<string, object> changed = new()
        {
            [nameof(StoreGame.AppId)] = 2u,
            [nameof(StoreGame.Name)] = "B",
            [nameof(StoreGame.TagIds)] = new[] { 3 },
            [nameof(StoreGame.Traits)] = GameTraits.CoOp,
            [nameof(StoreGame.ReviewPercent)] = 1,
            [nameof(StoreGame.ReviewCount)] = 11,
            [nameof(StoreGame.ReviewLabel)] = "Mixed",
            [nameof(StoreGame.Price)] = 1.5m,
            [nameof(StoreGame.PriceText)] = "$1.50",
            [nameof(StoreGame.OriginalPriceText)] = "$3.00",
            [nameof(StoreGame.DiscountPercent)] = 50,
            [nameof(StoreGame.ReleaseDate)] = DateTimeOffset.UnixEpoch,
            [nameof(StoreGame.IsComingSoon)] = true
        };
        System.Reflection.PropertyInfo[] settable = typeof(StoreGame).GetProperties().Where(x => x.CanWrite).ToArray();

        Assert.Equal(changed.Keys.Order(), settable.Select(x => x.Name).Order());
        Assert.All(settable, property =>
        {
            StoreGame other = Game(90, 10) with { };
            property.SetValue(other, changed[property.Name]);
            Assert.NotEqual(Game(90, 10), other);
        });
    }

    private StoreGame Game(int? percent, int count)
        => new() { AppId = 1, Name = "A", ReviewPercent = percent, ReviewCount = count };
}
