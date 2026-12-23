namespace Markwardt.SteamCurator.Tests;

public sealed class SeedDrawerTests
{
    private readonly Mock<Random> chance = new();
    private readonly Mock<IGameCloseness> closeness = new();

    // The games very similar to each other, and how close. All others are nothing alike.
    private readonly Dictionary<(uint, uint), double> near = [];
    private readonly SeedDrawer drawer;

    public SeedDrawerTests()
    {
        // Down the middle, so that the order of the games stands and the middle one of the near games is drawn.
        chance.Setup(x => x.NextDouble()).Returns(0.5);
        closeness.Setup(x => x.Between(It.IsAny<IGameEntry>(), It.IsAny<IGameEntry>()))
            .Returns((IGameEntry first, IGameEntry second) => near.GetValueOrDefault((Math.Min(first.AppId, second.AppId), Math.Max(first.AppId, second.AppId))));
        drawer = new(chance.Object);
    }

    [Fact]
    public void WithoutAddedGamesOneIsDrawnAndThenOnlyGamesVerySimilarToIt()
    {
        Alike(1, 3);
        Alike(1, 5);

        IReadOnlyList<IReadOnlyList<IGameEntry>> seeds = Draw(Games(1, 2, 3, 4, 5), [new() { Draws = 5 }]);

        Assert.Equal(1u, seeds[0][0].AppId);
        Assert.Equal([1u, 3u, 5u], Ids(seeds[0]));
    }

    [Fact]
    public void GamesAlikeOnlyByWayOfAnotherAreNotDrawn()
    {
        Alike(1, 2);
        Alike(2, 3);

        Assert.Equal([1u, 2u], Ids(Draw(Games(1, 2, 3), [new() { Draws = 5 }])[0]));
    }

    [Fact]
    public void GamesBarelyNotAlikeEnoughAreNotDrawn()
    {
        Alike(1, 2, 0.99);

        Assert.Equal([1u], Ids(Draw(Games(1, 2), [new() { Draws = 2 }])[0]));
    }

    [Fact]
    public void WithAddedGamesEveryDrawIsVerySimilarToOneOfThemAndTheyTakeTurns()
    {
        Alike(10, 1);
        Alike(10, 2);
        Alike(10, 3);
        Alike(20, 4);

        IReadOnlyList<IReadOnlyList<IGameEntry>> seeds = Draw(Games(1, 2, 3, 4, 5), [new() { Added = [.. Games(10, 20)], Draws = 2 }]);

        Assert.Equal([10u, 20u], seeds[0].Take(2).Select(x => x.AppId));
        Assert.Contains(seeds[0][2].AppId, new uint[] { 1, 2, 3 });
        Assert.Equal(4u, seeds[0][3].AppId);
        Assert.Equal(4, seeds[0].Count);
    }

    [Fact]
    public void AnAddedGameWithNothingLeftNearItPassesItsTurn()
    {
        Alike(10, 1);
        Alike(10, 2);

        Assert.Equal([1u, 2u, 10u, 20u], Ids(Draw(Games(1, 2), [new() { Added = [.. Games(20, 10)], Draws = 5 }])[0]));
    }

    [Fact]
    public void OnlyGamesAppraisedFavoriteOrLoveAreDrawn()
    {
        Alike(10, 1);
        Alike(10, 2);
        Alike(10, 3);
        Alike(10, 4);
        IGameEntry[] appraised = [Game(1, Appraisal.Favorite), Game(2, Appraisal.Love), Game(3, Appraisal.Like), Game(4, Appraisal.Hate)];

        Assert.Equal([1u, 2u, 10u], Ids(Draw(appraised, [new() { Added = [.. Games(10)], Draws = 5 }])[0]));
    }

    [Fact]
    public void NoGameIsDrawnForTwoGroupsAndThoseWithAddedGamesDrawFirst()
    {
        Alike(10, 1);

        IReadOnlyList<IReadOnlyList<IGameEntry>> seeds = Draw(Games(1, 2, 3), [new() { Draws = 1 }, new() { Added = [.. Games(10)], Draws = 1 }]);

        Assert.Equal([10u, 1u], seeds[1].Select(x => x.AppId));
        Assert.Equal([2u], Ids(seeds[0]));
    }

    [Fact]
    public void AGroupBeginsWithTheGameLeastLikeThoseOfTheOtherGroups()
    {
        Alike(1, 2);
        Alike(1, 3);

        IReadOnlyList<IReadOnlyList<IGameEntry>> seeds = Draw(Games(1, 2, 3, 4), [new() { Draws = 2 }, new() { Draws = 1 }]);

        Assert.Equal([1u, 3u], Ids(seeds[0]));
        Assert.Equal([4u], Ids(seeds[1]));
    }

    [Fact]
    public void OnlyTheClosestAreDrawnFromWhenManyAreNear()
    {
        chance.Setup(x => x.NextDouble()).Returns(0.999);
        for (uint appId = 1; appId <= 15; appId++)
        {
            Alike(100, appId, 30 - appId);
        }

        IReadOnlyList<IReadOnlyList<IGameEntry>> seeds = Draw(Games(Enumerable.Range(1, 15).Select(x => (uint)x).ToArray()), [new() { Added = [.. Games(100)], Draws = 1 }]);

        Assert.Equal(10u, seeds[0][1].AppId);
    }

    [Fact]
    public void RemovedGamesAreNeverDrawnAndNotUsedThoughAdded()
    {
        Alike(10, 1);
        Alike(10, 2);

        IReadOnlyList<IReadOnlyList<IGameEntry>> seeds = drawer.Draw(
            new() { Groups = [new() { Added = [.. Games(10, 11)], Draws = 5 }], Removed = new HashSet<uint> { 1, 11 } }, Games(1, 2), closeness.Object);

        Assert.Equal([2u, 10u], Ids(seeds[0]));
    }

    [Fact]
    public void AddedGamesIgnoreTheFiltersThatTheDrawnOnesPass()
    {
        Alike(10, 1);
        Alike(10, 2);
        IGameEntry tagged = Game(1, Appraisal.Love);
        tagged.Info = new() { AppId = 1, Name = "Tagged", TagIds = [7] };

        IReadOnlyList<IReadOnlyList<IGameEntry>> seeds = Draw(
            [tagged, Game(2, Appraisal.Love)], [new() { Added = [.. Games(10)], Draws = 5, Filter = new() { IncludedTags = [7] } }]);

        Assert.Equal([1u, 10u], Ids(seeds[0]));
    }

    [Fact]
    public void WithoutDrawsOnlyTheAddedGamesAreUsed()
    {
        Alike(10, 1);

        IReadOnlyList<IReadOnlyList<IGameEntry>> seeds = Draw(Games(1), [new() { Added = [.. Games(10)] }, new()]);

        Assert.Equal([10u], Ids(seeds[0]));
        Assert.Empty(seeds[1]);
    }

    [Fact]
    public void AGroupWithoutAddedGamesBeginsWithOneHavingWhatItWantsMoreOf()
    {
        closeness.Setup(x => x.Has(It.Is<IGameEntry>(y => y.AppId == 3), It.IsAny<IReadOnlyList<int>>())).Returns(1);

        Assert.Equal([3u], Ids(Draw(Games(1, 2, 3), [new() { Draws = 1, Favored = [5] }])[0]));
    }

    [Fact]
    public void AGroupDrawsNoneOfTheGamesItIsToBeLessLike()
    {
        Alike(10, 1);
        Alike(10, 2);

        Assert.Equal([2u, 10u], Ids(Draw(Games(1, 2), [new() { Added = [.. Games(10)], Draws = 5, Rejected = [.. Games(1)] }])[0]));
    }

    [Fact]
    public void DifferentGamesAreDrawnEachTime()
    {
        SeedDrawer unsettled = new(new Random(1));
        closeness.Setup(x => x.Between(It.IsAny<IGameEntry>(), It.IsAny<IGameEntry>())).Returns(1);
        HashSet<string> sets = [];

        for (int i = 0; i < 5; i++)
        {
            sets.Add(string.Join(',', Ids(unsettled.Draw(new() { Groups = [new() { Draws = 3 }] }, Games(Enumerable.Range(1, 40).Select(x => (uint)x).ToArray()), closeness.Object)[0])));
        }

        Assert.Equal(5, sets.Count);
    }

    private IReadOnlyList<IReadOnlyList<IGameEntry>> Draw(IReadOnlyList<IGameEntry> appraised, IReadOnlyList<GroupPlan> groups)
        => drawer.Draw(new() { Groups = groups }, appraised, closeness.Object);

    private void Alike(uint first, uint second, double closeness = 1)
        => near[(Math.Min(first, second), Math.Max(first, second))] = closeness;

    private IEnumerable<uint> Ids(IEnumerable<IGameEntry> games)
        => games.Select(x => x.AppId).Order();

    private IGameEntry[] Games(params uint[] appIds)
        => appIds.Select(x => Game(x, Appraisal.Love)).ToArray();

    private IGameEntry Game(uint appId, Appraisal appraisal)
        => new GameEntry(appId, Mock.Of<IGameActions>()) { Appraisal = appraisal };
}
