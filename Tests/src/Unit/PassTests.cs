namespace Markwardt.SteamCurator.Tests;

public sealed class PassTests
{
    private readonly TestLibrary test = new();
    private readonly LibraryViewModel library;

    public PassTests()
    {
        test.Add(1, "Alpha", 80, 100, 1);
        test.Defaults = new() { IncludedOwnership = TestOwnership.InLibrary };
        library = test.Create();
    }

    [Fact]
    public async Task PassingAGameIgnoresItOnSteamAndSavesItAsPassed()
    {
        IGameEntry game = await Open();

        await game.ToggleDismissalCommand.ExecuteAsync(Dismissal.Passed);

        test.Account.Verify(x => x.SetIgnored(test.Web, 1, true, It.IsAny<CancellationToken>()), Times.Once);
        Assert.True(game.IsPassed);
        Assert.True(game.IsDismissed);
        Assert.False(game.IsAvoided);
        Assert.Equal("Passed", game.TrackText);
        Assert.Equal(GameOwnership.Dismissed, game.Ownership & GameOwnership.Dismissed);
        Assert.Equal([1u], test.Passed);
        Assert.Empty(test.Avoided);
        Assert.Null(library.ErrorMessage);
    }

    [Fact]
    public async Task PassingAPassedGameBringsItBack()
    {
        test.Ignored.Add(1);
        test.Passed.Add(1);
        IGameEntry game = await Open();
        Assert.True(game.IsPassed);

        await game.ToggleDismissalCommand.ExecuteAsync(Dismissal.Passed);

        test.Account.Verify(x => x.SetIgnored(test.Web, 1, false, It.IsAny<CancellationToken>()), Times.Once);
        Assert.False(game.IsDismissed);
        Assert.Empty(test.Passed);
        Assert.Equal("Track", game.TrackText);
    }

    [Fact]
    public async Task AnIgnoredGameCountsAsAvoidedUntilItIsPassed()
    {
        test.Ignored.Add(1);
        IGameEntry game = await Open();
        Assert.True(game.IsAvoided);

        await game.ToggleDismissalCommand.ExecuteAsync(Dismissal.Passed);

        Assert.True(game.IsPassed);
        Assert.Equal([1u], test.Passed);
        test.Account.Verify(x => x.SetIgnored(It.IsAny<WebSignIn>(), It.IsAny<uint>(), It.IsAny<bool>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task APassedGameStaysPassedWhenItIsAppraised()
    {
        test.Ignored.Add(1);
        test.Passed.Add(1);
        IGameEntry game = await Open();

        await game.AppraiseCommand.ExecuteAsync(Appraisal.Love);

        Assert.True(game.IsPassed);
        Assert.True(game.IsIgnored);
        Assert.Equal([1u], test.Passed);
        Assert.Empty(test.Avoided);
    }

    [Fact]
    public async Task APassedGameIsNotRecommendedAndNothingIsLearnedFromIt()
    {
        test.Passed.Add(1);
        IGameEntry game = await Open();
        IRecommendationHost host = library;

        Assert.True(host.IsExcluded(game.AppId));
        Assert.Empty(host.GetDismissed());
    }

    [Fact]
    public async Task APassThatCannotBeSavedLeavesTheGameAsItWas()
    {
        IGameEntry game = await Open();
        test.DismissalStore.Setup(x => x.Set("user", 1, Dismissal.Passed, It.IsAny<CancellationToken>())).ThrowsAsync(new IOException("Disk full."));

        await game.ToggleDismissalCommand.ExecuteAsync(Dismissal.Passed);

        Assert.False(game.IsDismissed);
        Assert.Equal("Alpha: Not passed. Disk full.", library.ErrorMessage);
        test.Account.Verify(x => x.SetIgnored(It.IsAny<WebSignIn>(), It.IsAny<uint>(), It.IsAny<bool>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    private async Task<IGameEntry> Open()
    {
        test.Resumes(test.SignIn(new OwnedGame { AppId = 1, Name = "Alpha" }));
        await library.Open(test.Session);
        return library.Games.Single(x => x.AppId == 1);
    }
}
