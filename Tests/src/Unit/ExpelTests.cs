namespace Markwardt.SteamCurator.Tests;

public sealed class ExpelTests
{
    private readonly TestLibrary test = new();
    private readonly LibraryViewModel library;

    public ExpelTests()
    {
        test.Add(1, "Alpha", 80, 100, 1);
        test.Defaults = new() { IncludedOwnership = TestOwnership.InLibrary };
        library = test.Create();
    }

    [Fact]
    public async Task ExpellingAGameIgnoresItOnSteamAndSavesItAsExpelled()
    {
        IGameEntry game = await Open();

        await game.ToggleDismissalCommand.ExecuteAsync(Dismissal.Expelled);

        test.Account.Verify(x => x.SetIgnored(test.Web, 1, true, It.IsAny<CancellationToken>()), Times.Once);
        Assert.True(game.IsExpelled);
        Assert.True(game.IsDismissed);
        Assert.False(game.IsAvoided);
        Assert.Equal("Expelled", game.TrackText);
        Assert.Equal(GameOwnership.Dismissed, game.Ownership & GameOwnership.Dismissed);
        Assert.Equal([1u], test.Expelled);
        Assert.Empty(test.Avoided);
        Assert.Null(library.ErrorMessage);
    }

    [Fact]
    public async Task ExpellingAnExpelledGameBringsItBack()
    {
        test.Expelled.Add(1);
        IGameEntry game = await Open();
        Assert.True(game.IsExpelled);

        await game.ToggleDismissalCommand.ExecuteAsync(Dismissal.Expelled);

        Assert.False(game.IsDismissed);
        Assert.False(game.IsExpelled);
        Assert.Empty(test.Expelled);
        Assert.Equal("Track", game.TrackText);
    }

    [Fact]
    public async Task ADismissedGameIsExpelledAndAnExpelledOneIsDismissedWithoutAskingSteamAgain()
    {
        test.Ignored.Add(1);
        test.Avoided.Add(1);
        IGameEntry game = await Open();
        Assert.True(game.IsAvoided);

        await game.ToggleDismissalCommand.ExecuteAsync(Dismissal.Expelled);

        Assert.True(game.IsExpelled);
        Assert.Equal([1u], test.Expelled);
        Assert.Empty(test.Avoided);

        await game.ToggleDismissalCommand.ExecuteAsync(Dismissal.Avoided);

        Assert.True(game.IsAvoided);
        Assert.Equal([1u], test.Avoided);
        Assert.Empty(test.Expelled);
        test.Account.Verify(x => x.SetIgnored(It.IsAny<WebSignIn>(), It.IsAny<uint>(), It.IsAny<bool>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task ASimplyIgnoredGameIsDismissedAndCanBeExpelled()
    {
        test.Ignored.Add(1);
        IGameEntry game = await Open();
        Assert.True(game.IsAvoided);

        await game.ToggleDismissalCommand.ExecuteAsync(Dismissal.Expelled);

        Assert.True(game.IsExpelled);
        Assert.Equal([1u], test.Expelled);
    }

    [Fact]
    public async Task ExpellingATrackedGameStopsTrackingItAndTrackingAnExpelledGameBringsItBack()
    {
        IGameEntry game = await Open();
        await game.ToggleTrackCommand.ExecuteAsync(Tracking.Tracked);
        Assert.Equal(Tracking.Tracked, game.Tracking);

        await game.ToggleDismissalCommand.ExecuteAsync(Dismissal.Expelled);

        Assert.Null(game.Tracking);
        Assert.True(game.IsExpelled);

        await game.ToggleTrackCommand.ExecuteAsync(Tracking.Priority);

        Assert.Equal(Tracking.Priority, game.Tracking);
        Assert.False(game.IsDismissed);
        Assert.Empty(test.Expelled);
    }

    [Fact]
    public async Task ChoosingTheLevelAGameIsTrackedAtTakesTrackingAwayAndAnotherChangesIt()
    {
        IGameEntry game = await Open();

        await game.ToggleTrackCommand.ExecuteAsync(Tracking.Priority);
        Assert.Equal(Tracking.Priority, game.Tracking);

        await game.ToggleTrackCommand.ExecuteAsync(Tracking.Backburner);
        Assert.Equal(Tracking.Backburner, game.Tracking);

        await game.ToggleTrackCommand.ExecuteAsync(Tracking.Backburner);
        Assert.Null(game.Tracking);
    }

    [Fact]
    public async Task AnExpulsionThatCannotBeSavedLeavesTheGameAsItWas()
    {
        IGameEntry game = await Open();
        test.DismissalStore.Setup(x => x.Set("user", 1, Dismissal.Expelled, It.IsAny<CancellationToken>())).ThrowsAsync(new IOException("Disk full."));

        await game.ToggleDismissalCommand.ExecuteAsync(Dismissal.Expelled);

        Assert.False(game.IsDismissed);
        Assert.Equal("Alpha: Not expelled. Disk full.", library.ErrorMessage);
        test.Account.Verify(x => x.SetIgnored(It.IsAny<WebSignIn>(), It.IsAny<uint>(), It.IsAny<bool>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task ExpelledGamesWithoutAnAppraisalAreAmongThoseTheRecommendationsLearnFrom()
    {
        test.Expelled.Add(1);
        await Open();

        IReadOnlyList<IGameEntry> dismissed = ((IRecommendationHost)library).GetDismissed();

        Assert.Equal([1u], dismissed.Select(x => x.AppId));
        Assert.True(dismissed[0].IsExpelled);
    }

    [Fact]
    public async Task ClosingTheLibraryForgetsWhatWasLoaded()
    {
        test.Expelled.Add(1);
        await Open();

        library.Close();
        await Open();

        Assert.True(library.Games.Single().IsExpelled);
    }

    private async Task<IGameEntry> Open()
    {
        test.Resumes(test.SignIn(new OwnedGame { AppId = 1, Name = "Alpha" }));
        await library.Open(test.Session);
        return library.Games.Single(x => x.AppId == 1);
    }
}
