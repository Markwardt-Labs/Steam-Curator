namespace Markwardt.SteamCurator.Tests;

public sealed class ReviewCountFilterTests
{
    private readonly ReviewCountFilter filter = new();

    [Fact]
    public void OffersTenOneHundredOneThousandAndTenThousandAsLowestNumbers()
    {
        Assert.Equal(["10+", "100+", "1k+", "10k+"], filter.Shortcuts.Select(x => x.Label));

        filter.Shortcuts[2].ToggleCommand.Execute(null);

        Assert.Equal(1000, filter.Value.Minimum);
        Assert.Equal("1000", filter.MinimumText);
        Assert.Equal("1k And Up", filter.Summary);
        Assert.True(filter.Shortcuts[2].IsChosen);

        filter.Shortcuts[2].ToggleCommand.Execute(null);

        Assert.True(filter.Value.IsEmpty);
    }

    [Theory]
    [InlineData("250", 250)]
    [InlineData("1k", 1000)]
    [InlineData("2.5K", 2500)]
    [InlineData(" 10k ", 10000)]
    [InlineData("0", 0)]
    [InlineData("50 reviews", 50)]
    public void ReadsWholeNumbersWithOrWithoutAThousandsSuffix(string text, int expected)
    {
        filter.MinimumText = text;

        Assert.Equal(expected, filter.Value.Minimum);
        Assert.False(filter.IsMinimumInvalid);
    }

    [Theory]
    [InlineData("many")]
    [InlineData("1.5")]
    [InlineData("-5")]
    [InlineData("1,000")]
    [InlineData("0.0001k")]
    [InlineData("k")]
    public void NumbersThatNoGameCanHaveAreInvalidAndNotFilteredBy(string text)
    {
        filter.MaximumText = text;

        Assert.Null(filter.Value.Maximum);
        Assert.True(filter.IsMaximumInvalid);
    }

    [Theory]
    [InlineData(10, 20, "10 To 20")]
    [InlineData(1500, 2500, "1.5k To 2.5k")]
    [InlineData(1234, 5000, "1234 To 5k")]
    public void SaysTheBoundsShortened(int low, int high, string summary)
    {
        filter.Choose(new() { Minimum = low, Maximum = high });

        Assert.Equal(summary, filter.Summary);
    }

    [Fact]
    public void AGameWithoutReviewsPassesNoLowestNumber()
    {
        filter.MinimumText = "10";

        Assert.False(filter.Value.Contains(0));
        Assert.False(filter.Value.Contains(null));
        Assert.True(filter.Value.Contains(10));
    }
}
