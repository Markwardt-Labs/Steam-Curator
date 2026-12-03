namespace Markwardt.SteamCurator.Tests;

public sealed class TraitFilterTests
{
    private readonly TraitFilter filter = new();
    private int changes;

    public TraitFilterTests()
        => filter.Changed += () => changes++;

    [Fact]
    public void RequiresEveryIncludedTraitAndNoExcludedOne()
    {
        Choice("Single-player").IncludeCommand.Execute(null);
        Choice("Co-op").IncludeCommand.Execute(null);
        Choice("Adults only").ExcludeCommand.Execute(null);

        Assert.True(filter.Matches(GameTraits.SinglePlayer | GameTraits.CoOp | GameTraits.Multiplayer));
        Assert.False(filter.Matches(GameTraits.SinglePlayer));
        Assert.False(filter.Matches(GameTraits.SinglePlayer | GameTraits.CoOp | GameTraits.AdultOnly));
        Assert.True(filter.Excludes(GameTraits.AdultOnly));
        Assert.False(filter.Excludes(GameTraits.None));
        Assert.Equal(3, filter.ChosenCount);
        Assert.Equal(3, changes);
    }

    [Fact]
    public void NothingChosenLetsEveryGameThrough()
        => Assert.True(filter.Matches(GameTraits.None) && filter.Matches(GameTraits.AdultOnly));

    [Fact]
    public void ResettingUnchoosesEverythingWithoutSayingSo()
    {
        Choice("Multiplayer").IncludeCommand.Execute(null);
        changes = 0;

        filter.Reset();

        Assert.Equal(GameTraits.None, filter.Included);
        Assert.Equal(0, filter.ChosenCount);
        Assert.Equal(0, changes);
    }

    private ITagChoice Choice(string name)
        => filter.Choices.Single(x => x.Name == name);
}
