namespace Markwardt.SteamCurator.Tests;

public sealed class RecommendationFiltersTests
{
    private readonly RecommendationFilters filters = new();
    private int changes;

    public RecommendationFiltersTests()
    {
        filters.Tags.SetTags([new() { Id = 1, Name = "Action" }]);
        filters.Changed += () => changes++;
    }

    [Fact]
    public void StartWithNothingChosen()
    {
        Assert.Equal(0, filters.ChosenCount);
        Assert.False(filters.Rating.IsActive);
        Assert.False(filters.ReviewCount.IsActive);
        Assert.False(filters.Release.IsActive);
        Assert.False(filters.Price.IsActive);
        Assert.False(filters.Discount.IsActive);
    }

    [Fact]
    public void EachRangeFilterIsCountedAndSaysWhenItChanges()
    {
        filters.Rating.Shortcuts.Single(x => x.Label == "80%+").ToggleCommand.Execute(null);
        filters.ReviewCount.Shortcuts.Single(x => x.Label == "1k+").ToggleCommand.Execute(null);
        filters.Release.Shortcuts.Single(x => x.Label == "This Year").ToggleCommand.Execute(null);
        filters.Price.MaximumText = "20";
        filters.Discount.Shortcuts.Single(x => x.Label == "60%+").ToggleCommand.Execute(null);
        filters.Tags.Choices.Single().IncludeCommand.Execute(null);

        Assert.Equal(6, changes);
        Assert.Equal(6, filters.ChosenCount);
        Assert.Equal(60, filters.Discount.Value.Minimum);
        Assert.Equal(80, filters.Rating.Value.Minimum);
        Assert.Equal(1000, filters.ReviewCount.Value.Minimum);
        Assert.Equal(ReleasePeriod.ThisYear, filters.Release.Value.Period);
        Assert.Equal(20, filters.Price.Value.Maximum);
    }

    [Fact]
    public void ResetUnchoosesEverythingWithoutSayingSo()
    {
        filters.Rating.MinimumText = "70";
        filters.Price.MinimumText = "5";
        changes = 0;

        filters.Reset();

        Assert.Equal(0, filters.ChosenCount);
        Assert.Equal(string.Empty, filters.Rating.MinimumText);
        Assert.Equal(string.Empty, filters.Price.MinimumText);
        Assert.Equal(0, changes);
    }

    [Fact]
    public void GamesYetToBeReleasedHaveNoShortcutSinceNoneIsSuggested()
    {
        Assert.Equal(["This Year", "This Month", "This Week"], filters.Release.Shortcuts.Select(x => x.Label));
    }
}
