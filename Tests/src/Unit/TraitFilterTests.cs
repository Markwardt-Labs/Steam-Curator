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
        Choice("Singleplayer").IncludeCommand.Execute(null);
        Choice("Cooperative").IncludeCommand.Execute(null);
        Choice("Adult").ExcludeCommand.Execute(null);

        Assert.True(filter.Matches(GameTraits.SinglePlayer | GameTraits.CoOp | GameTraits.Multiplayer));
        Assert.False(filter.Matches(GameTraits.SinglePlayer));
        Assert.False(filter.Matches(GameTraits.SinglePlayer | GameTraits.CoOp | GameTraits.Adult));
        Assert.True(filter.Excludes(GameTraits.Adult));
        Assert.False(filter.Excludes(GameTraits.None));
        Assert.Equal(3, filter.ChosenCount);
        Assert.Equal(3, changes);
    }

    [Fact]
    public void NothingChosenLetsEveryGameThrough()
        => Assert.True(filter.Matches(GameTraits.None) && filter.Matches(GameTraits.Adult));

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

    [Fact]
    public void ChoosingReplacesWhatWasChosenWithExcludingWinning()
    {
        Choice("Multiplayer").IncludeCommand.Execute(null);
        changes = 0;

        filter.Choose(GameTraits.SinglePlayer | GameTraits.Adult, GameTraits.Adult);

        Assert.Equal(GameTraits.SinglePlayer, filter.Included);
        Assert.Equal(GameTraits.Adult, filter.Excluded);
        Assert.Equal(0, changes);
    }

    private ITagChoice Choice(string name)
        => filter.Choices.Single(x => x.Name == name);
}
