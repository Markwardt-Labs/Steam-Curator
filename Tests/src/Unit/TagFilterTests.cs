namespace Markwardt.SteamCurator.Tests;

public sealed class TagFilterTests
{
    private readonly TagFilter filter = new();
    private int changes;

    public TagFilterTests()
    {
        filter.SetTags([new() { Id = 1, Name = "Action" }, new() { Id = 2, Name = "Puzzle" }, new() { Id = 3, Name = "Horror" }]);
        filter.Changed += () => changes++;
    }

    [Fact]
    public void RequiresEveryIncludedTagAndNoExcludedOne()
    {
        Choice("Action").IncludeCommand.Execute(null);
        Choice("Puzzle").IncludeCommand.Execute(null);
        Choice("Horror").ExcludeCommand.Execute(null);

        Assert.True(filter.Matches([1, 2]));
        Assert.False(filter.Matches([1]));
        Assert.False(filter.Matches([1, 2, 3]));
        Assert.Equal(3, changes);
    }

    [Fact]
    public void ATagIsIncludedOrExcludedButNotBothAndChoosingAgainClearsIt()
    {
        ITagChoice action = Choice("Action");

        action.IncludeCommand.Execute(null);
        action.ExcludeCommand.Execute(null);
        Assert.False(action.IsIncluded);
        Assert.True(action.IsExcluded);

        action.ExcludeCommand.Execute(null);
        Assert.False(filter.HasChosen);
    }

    [Fact]
    public void SearchNarrowsTheChoicesButKeepsChosenOnesFirst()
    {
        Choice("Puzzle").IncludeCommand.Execute(null);

        filter.Search = "hor";

        Assert.Equal(["Puzzle", "Horror"], filter.Choices.Select(x => x.Name));
    }

    [Fact]
    public void ResettingUnchoosesEverythingWithoutSayingSo()
    {
        Choice("Action").IncludeCommand.Execute(null);
        Choice("Horror").ExcludeCommand.Execute(null);
        changes = 0;

        filter.Reset();

        Assert.False(filter.HasChosen);
        Assert.Empty(filter.Included);
        Assert.Empty(filter.Excluded);
        Assert.Equal(0, changes);
    }

    [Fact]
    public void ReloadingTagsKeepsTheChoices()
    {
        Choice("Action").IncludeCommand.Execute(null);

        filter.SetTags([new() { Id = 2, Name = "Puzzle" }]);

        Assert.Equal([1], filter.Included);
        Assert.Equal("Action", filter.Name(1));
    }

    [Fact]
    public void OfferingTheSameTagsAgainLeavesTheChoicesAlone()
    {
        IReadOnlyList<ITagChoice> choices = filter.Choices;

        filter.SetTags([new() { Id = 1, Name = "Action" }, new() { Id = 2, Name = "Puzzle" }, new() { Id = 3, Name = "Horror" }]);

        Assert.Same(choices, filter.Choices);
    }

    [Fact]
    public void ChoosingReplacesWhatWasChosenWithoutSayingSo()
    {
        Choice("Action").IncludeCommand.Execute(null);
        changes = 0;

        filter.Choose([new() { Id = 2, Name = "Puzzle" }], [new() { Id = 3, Name = "Horror" }]);

        Assert.Equal([2], filter.Included);
        Assert.Equal([3], filter.Excluded);
        Assert.False(Choice("Action").IsIncluded);
        Assert.Equal(0, changes);
    }

    [Fact]
    public void ATagChosenBeforeItIsOfferedKeepsItsChoiceUnderTheStoresName()
    {
        filter.Choose([new() { Id = 9, Name = "Old name" }], []);
        Assert.Equal("Old name", filter.Name(9));

        filter.SetTags([new() { Id = 9, Name = "New name" }]);

        Assert.Equal("New name", filter.Name(9));
        Assert.Equal([9], filter.Included);

        // The renamed choice still reports being changed.
        Choice("New name").IncludeCommand.Execute(null);
        Assert.Empty(filter.Included);
        Assert.Equal(1, changes);
    }

    private ITagChoice Choice(string name)
        => filter.Choices.Single(x => x.Name == name);
}
