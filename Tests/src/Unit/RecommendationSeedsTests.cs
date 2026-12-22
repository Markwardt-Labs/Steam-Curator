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
    public void StartWithTheDefaultOfTwelveFavoritesSixLovesAndFourLikes()
    {
        SeedChoice choice = seeds.Choose(host.Object.Entry);

        Assert.True(seeds.IsDefault);
        Assert.Equal("Default", seeds.Summary);
        Assert.Equal(["Favorite", "Love", "Like"], seeds.Counts.Select(x => x.Label));
        Assert.Equal([12, 6, 4], seeds.Counts.Select(x => x.Count));
        Assert.Equal(new SeedChoice().Shares, choice.Shares);
        Assert.Empty(choice.Added);
        Assert.Empty(choice.Removed);
        Assert.False(seeds.HasAdded);
        Assert.False(seeds.HasRemoved);
        Assert.Empty(seeds.Matches);
    }

    [Fact]
    public void ACountMovesOneAtATimeAndSaysSo()
    {
        ISeedCount favorite = seeds.Counts[0];

        favorite.DecreaseCommand.Execute(null);
        favorite.DecreaseCommand.Execute(null);

        Assert.Equal(10, favorite.Count);
        Assert.Equal(2, changes);
        Assert.False(seeds.IsDefault);
        Assert.Equal("10/6/4 Drawn", seeds.Summary);
        Assert.Equal([(Appraisal.Favorite, 10), (Appraisal.Love, 6), (Appraisal.Like, 4)], seeds.Choose(host.Object.Entry).Shares);

        favorite.IncreaseCommand.Execute(null);
        favorite.IncreaseCommand.Execute(null);

        Assert.True(seeds.IsDefault);
        Assert.Equal("Default", seeds.Summary);
    }

    [Fact]
    public void ACountStaysBetweenNoneAndThirty()
    {
        ISeedCount like = seeds.Counts[2];
        while (like.DecreaseCommand.CanExecute(null))
        {
            like.DecreaseCommand.Execute(null);
        }

        Assert.Equal(0, like.Count);
        Assert.False(like.DecreaseCommand.CanExecute(null));
        Assert.True(like.IncreaseCommand.CanExecute(null));
        while (like.IncreaseCommand.CanExecute(null))
        {
            like.IncreaseCommand.Execute(null);
        }

        Assert.Equal(30, like.Count);
        Assert.False(like.IncreaseCommand.CanExecute(null));
        Assert.True(like.DecreaseCommand.CanExecute(null));
        like.Set(500);
        Assert.Equal(30, like.Count);
        like.Set(-4);
        Assert.Equal(0, like.Count);
    }

    [Fact]
    public void ZeroingDrawsNoGameOfAnyAppraisalAndKeepsTheGamesChosenByHand()
    {
        seeds.Search = "alpha";
        seeds.Matches[0].AddCommand.Execute(null);
        seeds.Matches[1].RemoveCommand.Execute(null);
        changes = 0;

        seeds.ZeroCommand.Execute(null);

        Assert.Equal(1, changes);
        Assert.Equal([0, 0, 0], seeds.Counts.Select(x => x.Count));
        Assert.Equal("0/0/0 Drawn, 1 Added, 1 Removed", seeds.Summary);
        Assert.All(seeds.Choose(host.Object.Entry).Shares, x => Assert.Equal(0, x.Count));
        Assert.Single(seeds.Added);
        Assert.Single(seeds.Removed);
    }

    [Fact]
    public void ZeroingIsOnlyOfferedWhileSomeGameIsDrawn()
    {
        List<bool> offered = [];
        seeds.ZeroCommand.CanExecuteChanged += (_, _) => offered.Add(seeds.ZeroCommand.CanExecute(null));
        Assert.True(seeds.ZeroCommand.CanExecute(null));

        seeds.ZeroCommand.Execute(null);
        Assert.False(seeds.ZeroCommand.CanExecute(null));

        seeds.Counts[2].IncreaseCommand.Execute(null);
        Assert.True(seeds.ZeroCommand.CanExecute(null));

        seeds.Counts[2].DecreaseCommand.Execute(null);
        seeds.Reset();

        Assert.Equal([false, true, false, true], offered);
    }

    [Fact]
    public void SearchingFindsGamesToAddOrRemove()
    {
        seeds.Search = "alpha";

        Assert.Equal(["Alpha", "Alpha Two"], seeds.Matches.Select(x => x.Name));
        Assert.All(seeds.Matches, x => Assert.False(x.IsAdded || x.IsRemoved));
        host.Verify(x => x.FindGames("alpha", 8), Times.Once);

        seeds.Search = "  ";
        Assert.Empty(seeds.Matches);

        seeds.Search = " beta ";
        Assert.Equal(["Beta"], seeds.Matches.Select(x => x.Name));
        host.Verify(x => x.FindGames("beta", 8), Times.Once);
    }

    [Fact]
    public void AddingAGameUsesItAndSaysSo()
    {
        seeds.Search = "alpha";

        seeds.Matches[0].AddCommand.Execute(null);

        ISeedGame added = Assert.Single(seeds.Added);
        Assert.Equal((1u, "Alpha"), (added.AppId, added.Name));
        Assert.True(seeds.HasAdded);
        Assert.Equal(1, changes);
        Assert.False(seeds.IsDefault);
        Assert.Equal("1 Added", seeds.Summary);
        Assert.Equal([1u], seeds.Choose(host.Object.Entry).Added.Select(x => x.AppId));
        Assert.True(seeds.Matches[0].IsAdded);
        Assert.False(seeds.Matches[0].AddCommand.CanExecute(null));
        Assert.True(seeds.Matches[0].RemoveCommand.CanExecute(null));
        Assert.False(seeds.Matches[1].IsAdded);
    }

    [Fact]
    public void RemovingAGameKeepsItFromBeingDrawn()
    {
        seeds.Search = "beta";

        seeds.Matches[0].RemoveCommand.Execute(null);

        Assert.Equal([2u], seeds.Removed.Select(x => x.AppId));
        Assert.True(seeds.HasRemoved);
        Assert.Equal("1 Removed", seeds.Summary);
        Assert.Equal(new HashSet<uint> { 2 }, seeds.Choose(host.Object.Entry).Removed);
        Assert.True(seeds.Matches[0].IsRemoved);
        Assert.False(seeds.Matches[0].RemoveCommand.CanExecute(null));
    }

    [Fact]
    public void AGameIsAddedOrRemovedNotBoth()
    {
        seeds.Search = "beta";
        seeds.Matches[0].AddCommand.Execute(null);

        seeds.Matches[0].RemoveCommand.Execute(null);

        Assert.Empty(seeds.Added);
        Assert.Equal([2u], seeds.Removed.Select(x => x.AppId));

        seeds.Matches[0].AddCommand.Execute(null);

        Assert.Equal([2u], seeds.Added.Select(x => x.AppId));
        Assert.Empty(seeds.Removed);
        Assert.Equal("1 Added", seeds.Summary);
    }

    [Fact]
    public void AddingTheSameGameTwiceAddsItOnce()
    {
        seeds.Search = "beta";
        ISeedMatch match = seeds.Matches[0];

        match.AddCommand.Execute(null);
        match.AddCommand.Execute(null);

        Assert.Single(seeds.Added);
    }

    [Fact]
    public void ForgettingAGameTakesItOutOfItsList()
    {
        seeds.Search = "alpha";
        seeds.Matches[0].AddCommand.Execute(null);
        seeds.Matches[1].RemoveCommand.Execute(null);
        changes = 0;

        seeds.Added.Single().ForgetCommand.Execute(null);
        seeds.Removed.Single().ForgetCommand.Execute(null);

        Assert.Empty(seeds.Added);
        Assert.Empty(seeds.Removed);
        Assert.Equal(2, changes);
        Assert.True(seeds.IsDefault);
        Assert.All(seeds.Matches, x => Assert.False(x.IsAdded || x.IsRemoved));
    }

    [Fact]
    public void TheSummaryTellsEverythingThatDiffers()
    {
        seeds.Counts[1].DecreaseCommand.Execute(null);
        seeds.Search = "a";
        seeds.Matches[0].AddCommand.Execute(null);
        seeds.Matches[1].AddCommand.Execute(null);
        seeds.Matches[2].RemoveCommand.Execute(null);

        Assert.Equal("12/5/4 Drawn, 2 Added, 1 Removed", seeds.Summary);
    }

    [Fact]
    public void ResettingPutsEverythingBackToTheDefaultAndSaysSo()
    {
        seeds.Counts[0].Set(1);
        seeds.Search = "a";
        seeds.Matches[0].AddCommand.Execute(null);
        seeds.Matches[1].RemoveCommand.Execute(null);
        changes = 0;

        seeds.ResetCommand.Execute(null);

        Assert.Equal(1, changes);
        Assert.True(seeds.IsDefault);
        Assert.Equal([12, 6, 4], seeds.Counts.Select(x => x.Count));
        Assert.Empty(seeds.Added);
        Assert.Empty(seeds.Removed);
        Assert.Equal(string.Empty, seeds.Search);
        Assert.Empty(seeds.Matches);
    }

    [Fact]
    public void ResettingWithoutTheUserSaysNothing()
    {
        seeds.Counts[0].Set(1);
        seeds.Search = "beta";
        seeds.Matches[0].AddCommand.Execute(null);
        changes = 0;

        seeds.Reset();

        Assert.Equal(0, changes);
        Assert.True(seeds.IsDefault);
    }

    [Fact]
    public void ResettingFromTheDefaultIsHarmless()
    {
        seeds.ResetCommand.Execute(null);

        Assert.True(seeds.IsDefault);
    }

    [Fact]
    public void ChoosingGivesTheEntriesOfTheAddedGames()
    {
        seeds.Search = "alpha";
        seeds.Matches[1].AddCommand.Execute(null);
        seeds.Matches[0].AddCommand.Execute(null);

        SeedChoice choice = seeds.Choose(host.Object.Entry);

        Assert.Equal(["Alpha Two", "Alpha"], choice.Added.Select(x => x.Name));
    }

    [Fact]
    public void RaisesPropertyChangesForWhatTheViewShows()
    {
        List<string?> raised = [];
        seeds.PropertyChanged += (_, args) => raised.Add(args.PropertyName);
        seeds.Search = "beta";

        seeds.Matches[0].AddCommand.Execute(null);

        Assert.Contains(nameof(IRecommendationSeeds.Added), raised);
        Assert.Contains(nameof(IRecommendationSeeds.HasAdded), raised);
        Assert.Contains(nameof(IRecommendationSeeds.IsDefault), raised);
        Assert.Contains(nameof(IRecommendationSeeds.Summary), raised);
        Assert.Contains(nameof(IRecommendationSeeds.Matches), raised);
    }

    private IGameEntry Entry(uint appId, string name)
        => new GameEntry(appId, Mock.Of<IGameActions>()) { Info = new() { AppId = appId, Name = name } };
}
