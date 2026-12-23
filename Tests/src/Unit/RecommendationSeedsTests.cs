namespace Markwardt.SteamCurator.Tests;

public sealed class RecommendationSeedsTests
{
    private readonly Mock<IRecommendationHost> host = new();
    private readonly RecommendationSeeds seeds;
    private readonly List<IGameEntry> known = [];
    private int changes;

    public RecommendationSeedsTests()
    {
        known.AddRange([Entry(1, "Alpha"), Entry(2, "Beta"), Entry(3, "Alpha Two")]);
        host.Setup(x => x.FindGames(It.IsAny<string>(), It.IsAny<int>()))
            .Returns((string term, int limit) => [.. known.Where(x => x.Name.Contains(term, StringComparison.OrdinalIgnoreCase)).Take(limit)]);
        host.Setup(x => x.Entry(It.IsAny<uint>())).Returns((uint appId) => known.Single(x => x.AppId == appId));
        seeds = new(host.Object);
        seeds.Changed += () => changes++;
    }

    [Fact]
    public void StartsWithThreeGroupsThatEachDrawFive()
    {
        Assert.Equal(["GROUP 1", "GROUP 2", "GROUP 3"], seeds.Groups.Select(x => x.Title));
        Assert.All(seeds.Groups, x => Assert.Equal((5, "5 Drawn", false), (x.Draws, x.Summary, x.Added.HasItems)));
        Assert.False(seeds.Removed.HasItems);
        Assert.Equal(0, seeds.ChosenCount);
        Assert.True(seeds.Capture().Matches(new SeedSetup()));
        Assert.Equal([(1, 5), (2, 5), (3, 5)], seeds.Plan(host.Object.Entry).Groups.Select(x => (x.Number, x.Draws)));
    }

    [Fact]
    public void DrawsMoveOneAtATimeBetweenNoneAndThirty()
    {
        ISeedGroup group = seeds.Groups[0];

        group.FewerCommand.Execute(null);

        Assert.Equal(4, group.Draws);
        Assert.Equal("4 Drawn", group.Summary);
        Assert.Equal(1, changes);
        while (group.FewerCommand.CanExecute(null))
        {
            group.FewerCommand.Execute(null);
        }

        Assert.Equal(0, group.Draws);
        while (group.MoreCommand.CanExecute(null))
        {
            group.MoreCommand.Execute(null);
        }

        Assert.Equal(30, group.Draws);
    }

    [Fact]
    public void SearchingFindsGamesByName()
    {
        IPicker<NamedGame> added = seeds.Groups[0].Added;
        added.Search = " alpha ";

        Assert.Equal(["Alpha", "Alpha Two"], added.Matches.Select(x => x.Name));
        Assert.All(added.Matches, x => Assert.False(x.IsChosen));
        host.Verify(x => x.FindGames("alpha", 8), Times.Once);

        added.Search = "  ";
        Assert.Empty(added.Matches);
    }

    [Fact]
    public void AGameIsAddedOnceToAGroup()
    {
        ISeedGroup group = seeds.Groups[1];
        group.Added.Search = "alpha";
        IPickerMatch match = group.Added.Matches[0];

        match.ChooseCommand.Execute(null);
        match.ChooseCommand.Execute(null);

        Assert.Equal((1u, "Alpha"), (Assert.Single(group.Added.Items).Id, group.Added.Items[0].Name));
        Assert.Equal("1 Added, 5 Drawn", group.Summary);
        Assert.Equal(1, changes);
        Assert.True(group.Added.Matches[0].IsChosen);
        Assert.False(group.Added.Matches[0].ChooseCommand.CanExecute(null));
        Assert.Equal([0, 1, 0], seeds.Plan(host.Object.Entry).Groups.Select(x => x.Added.Count));
    }

    [Fact]
    public void AGameIsEitherAddedOrNeverDrawn()
    {
        Add(seeds.Groups[0].Added, "beta");
        Add(seeds.Groups[2].Added, "beta");

        Add(seeds.Removed, "beta");

        Assert.All(seeds.Groups, x => Assert.False(x.Added.HasItems));
        Assert.Equal([2u], seeds.Removed.Items.Select(x => x.Id));
        Assert.Equal(new HashSet<uint> { 2 }, seeds.Plan(host.Object.Entry).Removed);

        Add(seeds.Groups[0].Added, "beta");

        Assert.False(seeds.Removed.HasItems);
    }

    [Fact]
    public void TakingAGameBackOutSaysSo()
    {
        Add(seeds.Groups[0].Added, "beta");
        Add(seeds.Removed, "two");
        changes = 0;

        seeds.Groups[0].Added.Items.Single().ForgetCommand.Execute(null);
        seeds.Removed.Items.Single().ForgetCommand.Execute(null);

        Assert.Equal(2, changes);
        Assert.True(seeds.Capture().Matches(new SeedSetup()));
    }

    [Fact]
    public void GroupsAreAddedAndRemovedSaveTheLast()
    {
        seeds.AddGroupCommand.Execute(null);
        Assert.Equal(["GROUP 1", "GROUP 2", "GROUP 3", "GROUP 4"], seeds.Groups.Select(x => x.Title));
        Assert.Equal(5, seeds.Groups[3].Draws);

        ISeedGroup second = seeds.Groups[1];
        ISeedGroup third = seeds.Groups[2];
        second.RemoveCommand.Execute(null);

        Assert.Same(third, seeds.Groups[1]);
        Assert.Equal("GROUP 2", third.Title);
        Assert.Equal(2, changes);

        seeds.Groups[2].RemoveCommand.Execute(null);
        seeds.Groups[1].RemoveCommand.Execute(null);

        Assert.False(Assert.Single(seeds.Groups).RemoveCommand.CanExecute(null));
    }

    [Fact]
    public void ZeroingHasNoGroupDrawAndKeepsTheAddedGames()
    {
        Add(seeds.Groups[0].Added, "beta");
        changes = 0;

        seeds.ZeroCommand.Execute(null);

        Assert.Equal(1, changes);
        Assert.All(seeds.Groups, x => Assert.Equal(0, x.Draws));
        Assert.Equal(["1 Added", "0 Drawn", "0 Drawn"], seeds.Groups.Select(x => x.Summary));
        Assert.False(seeds.ZeroCommand.CanExecute(null));

        seeds.Groups[1].MoreCommand.Execute(null);

        Assert.True(seeds.ZeroCommand.CanExecute(null));
    }

    [Fact]
    public void EachGroupIsFilteredByItsOwnFiltersAndTheGlobalOnes()
    {
        seeds.SetTags([new() { Id = 1, Name = "Action" }, new() { Id = 2, Name = "Puzzle" }]);

        Click(seeds.Filters, "Action");
        Click(seeds.Groups[1].Filters, "Puzzle");

        RecommendationPlan plan = seeds.Plan(host.Object.Entry);
        Assert.Equal([1], plan.Groups[0].Filter.IncludedTags);
        Assert.Equal([1, 2], plan.Groups[1].Filter.IncludedTags);
        Assert.Equal(2, seeds.ChosenCount);
        Assert.Equal("5 Drawn, 1 Filter", seeds.Groups[1].Summary);
        Assert.Equal(2, changes);
    }

    [Fact]
    public void AGroupAddedLaterHasTheTagsAndDescriptorsOfTheOthers()
    {
        seeds.SetTags([new() { Id = 1, Name = "Action" }]);
        seeds.SetDescriptors([new() { Id = 7, Name = "Gore" }, new() { Id = 8, Name = "Ghosts" }]);
        seeds.Rank(new Dictionary<int, int> { [7] = 40 });

        seeds.AddGroupCommand.Execute(null);

        IRecommendationFilters filters = seeds.Groups[3].Filters;
        Assert.Equal(["Action"], filters.Tags.Choices.Select(x => x.Name));
        Assert.Equal(["Gore"], filters.DescriptorSections.Positive.Choices.Select(x => x.Name));
        Assert.Equal(["Ghosts"], filters.DescriptorSections.Neutral.Choices.Select(x => x.Name));
    }

    [Fact]
    public void ASetupIsTakenAsItWasCaptured()
    {
        seeds.SetTags([new() { Id = 1, Name = "Action" }, new() { Id = 2, Name = "Puzzle" }]);
        Add(seeds.Groups[0].Added, "beta");
        Add(seeds.Removed, "two");
        seeds.Groups[1].FewerCommand.Execute(null);
        Click(seeds.Filters, "Puzzle");
        seeds.Groups[2].Filters.Rating.MinimumText = "80";
        seeds.AddGroupCommand.Execute(null);
        SeedSetup kept = seeds.Capture();
        ISeedGroup first = seeds.Groups[0];
        changes = 0;

        seeds.Apply(new SeedSetup());

        Assert.Equal(1, changes);
        Assert.Same(first, seeds.Groups[0]);
        Assert.Equal(3, seeds.Groups.Count);
        Assert.True(seeds.Capture().Matches(new SeedSetup()));
        Assert.False(kept.Matches(new SeedSetup()));

        seeds.Apply(kept);

        Assert.True(seeds.Capture().Matches(kept));
        Assert.Equal(4, seeds.Groups.Count);
        Assert.Equal(["Beta"], seeds.Groups[0].Added.Items.Select(x => x.Name));
        Assert.Equal(4, seeds.Groups[1].Draws);
        Assert.Equal("80", seeds.Groups[2].Filters.Rating.MinimumText);
        Assert.Equal([2], seeds.Filters.Tags.Included);
    }

    [Fact]
    public void ResettingWithoutTheUserSaysNothing()
    {
        Add(seeds.Groups[0].Added, "beta");
        seeds.Groups[0].Added.Search = "beta";
        seeds.AddGroupCommand.Execute(null);
        changes = 0;

        seeds.Reset();

        Assert.Equal(0, changes);
        Assert.Equal(string.Empty, seeds.Groups[0].Added.Search);
        Assert.True(seeds.Capture().Matches(new SeedSetup()));
    }

    [Fact]
    public void RejectingAGameDropsItFromTheAddedOnesWithoutSayingTheSeedChanged()
    {
        ISeedGroup group = seeds.Groups[0];
        Add(group.Added, "beta");
        changes = 0;

        group.Reject(new() { AppId = 2, Name = "Beta" });

        Assert.Equal(0, changes);
        Assert.False(group.Added.HasItems);
        Assert.Equal("5 Drawn, 1 Less Like", group.Summary);
        Assert.Equal([2u], seeds.Plan(host.Object.Entry).Groups[0].Rejected.Select(x => x.AppId));
        Assert.False(seeds.Capture().Matches(new SeedSetup()));

        group.Rejected.Items.Single().ForgetCommand.Execute(null);

        Assert.Equal(1, changes);
        Assert.True(seeds.Capture().Matches(new SeedSetup()));
    }

    [Fact]
    public void AddingAGameToAGroupAndToWhatItIsToBeLessLikeDropsItFromTheOther()
    {
        ISeedGroup group = seeds.Groups[0];
        Add(group.Rejected, "beta");

        Add(group.Added, "beta");

        Assert.False(group.Rejected.HasItems);
        Add(group.Rejected, "beta");
        Assert.False(group.Added.HasItems);
        Assert.True(changes > 0);
    }

    [Fact]
    public void DescriptorsToWantMoreOfAreFoundByNameAndKeptByTheSeed()
    {
        ISeedGroup group = seeds.Groups[0];
        Assert.False(group.HasDescriptors);
        seeds.SetDescriptors([new() { Id = 4, Name = "Extreme gore" }, new() { Id = 5, Name = "Gore" }, new() { Id = 6, Name = "Ghosts" }]);
        group.Favored.Search = "gore";

        Assert.Equal(["Gore", "Extreme gore"], group.Favored.Matches.Select(x => x.Name));
        group.Favored.Matches[0].ChooseCommand.Execute(null);

        Assert.True(group.HasDescriptors);
        Assert.Equal("5 Drawn, 1 More Of", group.Summary);
        Assert.Equal([5], seeds.Plan(host.Object.Entry).Groups[0].Favored);
        SeedSetup kept = seeds.Capture();
        Assert.False(kept.Matches(new SeedSetup()));

        // A descriptor renamed is listed by its new name, and one removed counts for nothing.
        seeds.SetDescriptors([new() { Id = 5, Name = "Blood" }]);
        Assert.Equal(["Blood"], group.Favored.Items.Select(x => x.Name));
        seeds.SetDescriptors([]);
        Assert.Empty(seeds.Plan(host.Object.Entry).Groups[0].Favored);

        seeds.Reset();
        Assert.False(group.Favored.HasItems);
        seeds.Apply(kept);
        Assert.True(seeds.Capture().Matches(kept));
    }

    private void Add(IPicker<NamedGame> picker, string term)
    {
        picker.Search = term;
        picker.Matches[0].ChooseCommand.Execute(null);
    }

    private void Click(IRecommendationFilters filters, string tag)
        => filters.Tags.Choices.Single(x => x.Name == tag).IncludeCommand.Execute(null);

    private IGameEntry Entry(uint appId, string name)
        => new GameEntry(appId, Mock.Of<IGameActions>()) { Info = new() { AppId = appId, Name = name } };
}
