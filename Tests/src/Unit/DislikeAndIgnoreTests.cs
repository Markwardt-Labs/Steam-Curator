namespace Markwardt.SteamCurator.Tests;

public sealed class DislikeAndIgnoreTests
{
    private readonly TestLibrary test = new();
    private readonly LibraryViewModel library;

    public DislikeAndIgnoreTests()
    {
        test.Add(1, "Alpha");
        test.Defaults = new() { IncludedOwnership = TestOwnership.InLibrary };
        library = test.Create();
    }

    [Theory]
    [InlineData("Dislike")]
    [InlineData("Hate")]
    public async Task AppraisingAGameBadlyIgnoresItOnSteam(string appraisal)
    {
        IGameEntry game = await Open();

        await Appraise(game, appraisal);

        test.Account.Verify(x => x.SetIgnored(test.Web, 1, true, It.IsAny<CancellationToken>()), Times.Once);
        Assert.True(game.IsIgnored);
        Assert.Equal(appraisal, game.AppraisalText);
        Assert.Null(library.ErrorMessage);
    }

    [Theory]
    [InlineData("Favorite")]
    [InlineData("Love")]
    [InlineData("Like")]
    [InlineData(null)]
    public async Task OtherAppraisalsLeaveAGameThatIsNotIgnoredAlone(string? appraisal)
    {
        IGameEntry game = await Open();

        await Appraise(game, appraisal);

        VerifyNothingChanged();
        Assert.False(game.IsIgnored);
        Assert.Null(library.ErrorMessage);
    }

    [Theory]
    [InlineData("Favorite")]
    [InlineData("Love")]
    [InlineData("Like")]
    public async Task AppraisingAGameIgnoredForBeingDislikedLikeOrHigherUnignoresIt(string appraisal)
    {
        test.Ignored.Add(1);
        test.Appraisals[1] = Appraisal.Dislike;
        IGameEntry game = await Open();

        await Appraise(game, appraisal);

        test.Account.Verify(x => x.SetIgnored(test.Web, 1, false, It.IsAny<CancellationToken>()), Times.Once);
        Assert.False(game.IsIgnored);
        Assert.False(game.IsDismissed);
        Assert.Equal(appraisal, game.Appraisal?.ToString());
        Assert.Null(library.ErrorMessage);
    }

    [Theory]
    [InlineData("Favorite")]
    [InlineData("Love")]
    [InlineData("Like")]
    [InlineData("Dislike")]
    [InlineData("Hate")]
    public async Task AppraisingAGameThatWasOnlyIgnoredLeavesItDismissedAndSavesIt(string appraisal)
    {
        test.Ignored.Add(1);
        IGameEntry game = await Open();

        await Appraise(game, appraisal);

        VerifyNothingChanged();
        Assert.True(game.IsIgnored);
        Assert.True(game.IsDismissed);
        Assert.Equal(appraisal, game.Appraisal?.ToString());
        Assert.Equal([1u], test.Dismissed);
        Assert.Equal(GameOwnership.Dismissed, game.Ownership & GameOwnership.Dismissed);
        Assert.Null(library.ErrorMessage);
    }

    [Theory]
    [InlineData("Like")]
    [InlineData("Dislike")]
    [InlineData(null)]
    public async Task AppraisingADismissedGameLeavesItDismissedAndIgnored(string? appraisal)
    {
        test.Ignored.Add(1);
        test.Dismissed.Add(1);
        test.Appraisals[1] = Appraisal.Hate;
        IGameEntry game = await Open();

        await Appraise(game, appraisal);

        VerifyNothingChanged();
        Assert.True(game.IsIgnored);
        Assert.True(game.IsDismissed);
        Assert.Equal([1u], test.Dismissed);
    }

    [Fact]
    public async Task AGameThatIsNotAppraisedBecauseItsDismissalCouldNotBeSavedStaysAsItWas()
    {
        test.Ignored.Add(1);
        IGameEntry game = await Open();
        test.DismissalStore.Setup(x => x.Set("user", 1, true, It.IsAny<CancellationToken>())).ThrowsAsync(new IOException("Disk full."));

        await Appraise(game, "Like");

        Assert.Null(game.Appraisal);
        Assert.True(game.IsDismissed);
        Assert.Equal("Alpha: Not appraised. Disk full.", library.ErrorMessage);
    }

    [Fact]
    public async Task AGameSavedAsDismissedIsDismissedWhetherOrNotSteamIgnoresIt()
    {
        test.Dismissed.Add(1);
        IGameEntry game = await Open();

        Assert.True(game.IsDismissed);
        Assert.False(game.IsIgnored);
        Assert.Equal("Undismiss", game.DismissActionText);

        await game.ToggleDismissCommand.ExecuteAsync(null);

        VerifyNothingChanged();
        Assert.False(game.IsDismissed);
        Assert.Empty(test.Dismissed);
    }

    [Fact]
    public async Task RemovingTheAppraisalOfADislikedGameUnignoresIt()
    {
        test.Ignored.Add(1);
        test.Appraisals[1] = Appraisal.Dislike;
        IGameEntry game = await Open();

        await Appraise(game, null);

        test.Account.Verify(x => x.SetIgnored(test.Web, 1, false, It.IsAny<CancellationToken>()), Times.Once);
        Assert.False(game.IsIgnored);
        Assert.Null(game.Appraisal);
    }

    [Fact]
    public async Task ADismissedGameStaysDismissedWhenNoAppraisalIsChosen()
    {
        test.Ignored.Add(1);
        IGameEntry game = await Open();

        await Appraise(game, null);

        VerifyNothingChanged();
        Assert.True(game.IsDismissed);
    }

    [Fact]
    public async Task DismissingAGameIgnoresItOnSteam()
    {
        IGameEntry game = await Open();

        await game.ToggleDismissCommand.ExecuteAsync(null);

        test.Account.Verify(x => x.SetIgnored(test.Web, 1, true, It.IsAny<CancellationToken>()), Times.Once);
        Assert.True(game.IsDismissed);
        Assert.Equal("Undismiss", game.DismissActionText);
        Assert.Equal(GameOwnership.Dismissed, game.Ownership & GameOwnership.Dismissed);
        Assert.Equal([1u], test.Dismissed);
        Assert.True(game.ToggleDismissCommand.CanExecute(null));
        Assert.Null(library.ErrorMessage);
    }

    [Theory]
    [InlineData("Favorite")]
    [InlineData("Like")]
    public async Task AnAppraisedGameCanBeDismissedAndKeepsItsAppraisal(string appraisal)
    {
        test.Appraisals[1] = Enum.Parse<Appraisal>(appraisal);
        IGameEntry game = await Open();
        Assert.False(game.IsDismissed);

        await game.ToggleDismissCommand.ExecuteAsync(null);

        test.Account.Verify(x => x.SetIgnored(test.Web, 1, true, It.IsAny<CancellationToken>()), Times.Once);
        Assert.True(game.IsDismissed);
        Assert.Equal(appraisal, game.Appraisal?.ToString());
        Assert.Equal([1u], test.Dismissed);
        Assert.Equal("Undismiss", game.DismissActionText);
        Assert.Null(library.ErrorMessage);
    }

    [Fact]
    public async Task ADislikedGameIsDismissedWithoutAskingSteamAgain()
    {
        test.Ignored.Add(1);
        test.Appraisals[1] = Appraisal.Hate;
        IGameEntry game = await Open();
        Assert.False(game.IsDismissed);

        await game.ToggleDismissCommand.ExecuteAsync(null);

        VerifyNothingChanged();
        Assert.True(game.IsDismissed);
        Assert.Equal([1u], test.Dismissed);
    }

    [Fact]
    public async Task BringingBackADismissedAppraisedGameUnignoresItAndKeepsItsAppraisal()
    {
        test.Ignored.Add(1);
        test.Appraisals[1] = Appraisal.Love;
        test.Dismissed.Add(1);
        IGameEntry game = await Open();
        Assert.True(game.IsDismissed);

        await game.ToggleDismissCommand.ExecuteAsync(null);

        test.Account.Verify(x => x.SetIgnored(test.Web, 1, false, It.IsAny<CancellationToken>()), Times.Once);
        Assert.False(game.IsDismissed);
        Assert.False(game.IsIgnored);
        Assert.Equal(Appraisal.Love, game.Appraisal);
        Assert.Empty(test.Dismissed);
    }

    [Fact]
    public async Task BringingBackADismissedDislikedGameLeavesItIgnoredByItsAppraisal()
    {
        test.Ignored.Add(1);
        test.Appraisals[1] = Appraisal.Dislike;
        test.Dismissed.Add(1);
        IGameEntry game = await Open();

        await game.ToggleDismissCommand.ExecuteAsync(null);

        VerifyNothingChanged();
        Assert.False(game.IsDismissed);
        Assert.True(game.IsIgnored);
        Assert.Empty(test.Dismissed);
    }

    [Fact]
    public async Task TrackingADismissedAppraisedGameBringsItBack()
    {
        test.Ignored.Add(1);
        test.Appraisals[1] = Appraisal.Like;
        test.Dismissed.Add(1);
        IGameEntry game = await Open();

        await game.TrackCommand.ExecuteAsync(Tracking.Priority);

        test.Account.Verify(x => x.SetIgnored(test.Web, 1, false, It.IsAny<CancellationToken>()), Times.Once);
        Assert.False(game.IsDismissed);
        Assert.Equal(Appraisal.Like, game.Appraisal);
        Assert.Empty(test.Dismissed);
    }

    [Fact]
    public async Task DismissingADismissedGameBringsItBack()
    {
        test.Ignored.Add(1);
        IGameEntry game = await Open();

        await game.ToggleDismissCommand.ExecuteAsync(null);

        test.Account.Verify(x => x.SetIgnored(test.Web, 1, false, It.IsAny<CancellationToken>()), Times.Once);
        Assert.False(game.IsDismissed);
        Assert.Equal("Dismiss", game.DismissActionText);
        Assert.Empty(test.Dismissed);
    }

    [Theory]
    [InlineData("Backburner")]
    [InlineData("Tracked")]
    [InlineData("Priority")]
    public async Task TrackingADismissedGameBringsItBack(string level)
    {
        test.Ignored.Add(1);
        IGameEntry game = await Open();

        await game.TrackCommand.ExecuteAsync(Enum.Parse<Tracking>(level));

        test.Account.Verify(x => x.SetIgnored(test.Web, 1, false, It.IsAny<CancellationToken>()), Times.Once);
        Assert.False(game.IsDismissed);
        Assert.False(game.IsIgnored);
        Assert.Equal(level, game.TrackText);
        Assert.Null(library.ErrorMessage);
    }

    [Fact]
    public async Task TrackingAGameThatIsNotDismissedLeavesTheIgnoringAlone()
    {
        IGameEntry game = await Open();

        await game.TrackCommand.ExecuteAsync(Tracking.Priority);

        VerifyNothingChanged();
    }

    [Fact]
    public async Task TrackingAnAppraisedGameIgnoredForBeingDislikedLeavesItIgnored()
    {
        test.Ignored.Add(1);
        test.Appraisals[1] = Appraisal.Dislike;
        IGameEntry game = await Open();

        await game.TrackCommand.ExecuteAsync(Tracking.Priority);

        VerifyNothingChanged();
        Assert.True(game.IsIgnored);
        Assert.Equal(Tracking.Priority, game.Tracking);
    }

    [Fact]
    public async Task ATrackedGameThatCannotBeBroughtBackStaysTrackedAndSaysSo()
    {
        test.Ignored.Add(1);
        IGameEntry game = await Open();
        Refuse();

        await game.TrackCommand.ExecuteAsync(Tracking.Tracked);

        Assert.Equal(Tracking.Tracked, game.Tracking);
        Assert.True(game.IsIgnored);
        Assert.Equal("Alpha: Tracked, but still dismissed. Busy.", library.ErrorMessage);
    }

    [Fact]
    public async Task DismissingATrackedGameStopsTrackingIt()
    {
        test.Tracked[1] = Tracking.Priority;
        IGameEntry game = await Open();
        Assert.True(game.IsTracked);

        await game.ToggleDismissCommand.ExecuteAsync(null);

        Assert.False(game.IsTracked);
        Assert.True(game.IsDismissed);
        Assert.Empty(test.Tracked);
        test.Account.Verify(x => x.SetIgnored(test.Web, 1, true, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task DismissingAWishlistedGameTakesItOffTheWishlist()
    {
        test.Add(2, "Beta");
        test.Wishlist.Add(2);
        await Open();
        IGameEntry game = ((IRecommendationHost)library).Entry(2);
        Assert.True(game.IsTracked);

        await game.ToggleDismissCommand.ExecuteAsync(null);

        test.Account.Verify(x => x.SetWishlisted(test.Web, 2, false, It.IsAny<CancellationToken>()), Times.Once);
        test.Account.Verify(x => x.SetIgnored(test.Web, 2, true, It.IsAny<CancellationToken>()), Times.Once);
        Assert.False(game.IsTracked);
        Assert.True(game.IsDismissed);
    }

    [Fact]
    public async Task ATrackedGameThatCannotBeUntrackedIsNotDismissed()
    {
        test.Add(2, "Beta");
        test.Wishlist.Add(2);
        test.Account.Setup(x => x.SetWishlisted(It.IsAny<WebSignIn>(), It.IsAny<uint>(), It.IsAny<bool>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new SteamStoreException("Refused."));
        await Open();
        IGameEntry game = ((IRecommendationHost)library).Entry(2);

        await game.ToggleDismissCommand.ExecuteAsync(null);

        VerifyNothingChanged();
        Assert.True(game.IsTracked);
        Assert.False(game.IsDismissed);
        Assert.Equal("Beta: Not dismissed. Refused.", library.ErrorMessage);
    }

    [Fact]
    public async Task ADismissalSteamWillNotIgnoreIsStillKeptAndSaysSo()
    {
        Refuse();
        IGameEntry game = await Open();

        await game.ToggleDismissCommand.ExecuteAsync(null);

        Assert.True(game.IsDismissed);
        Assert.False(game.IsIgnored);
        Assert.Equal([1u], test.Dismissed);
        Assert.Equal("Alpha: Dismissed here, but Steam did not ignore it. Busy.", library.ErrorMessage);
    }

    [Fact]
    public async Task ADismissalThatCannotBeSavedDoesNotAskSteamToIgnoreTheGame()
    {
        IGameEntry game = await Open();
        test.DismissalStore.Setup(x => x.Set("user", 1, true, It.IsAny<CancellationToken>())).ThrowsAsync(new IOException("Disk full."));

        await game.ToggleDismissCommand.ExecuteAsync(null);

        VerifyNothingChanged();
        Assert.False(game.IsDismissed);
        Assert.Equal("Alpha: Not dismissed. Disk full.", library.ErrorMessage);
    }

    [Fact]
    public async Task AnAppraisedGameIsBroughtBackEvenIfSteamWillNotUnignoreIt()
    {
        test.Ignored.Add(1);
        test.Appraisals[1] = Appraisal.Like;
        test.Dismissed.Add(1);
        IGameEntry game = await Open();
        Refuse();

        await game.ToggleDismissCommand.ExecuteAsync(null);

        Assert.False(game.IsDismissed);
        Assert.Empty(test.Dismissed);
        Assert.Equal("Alpha: No longer dismissed, but Steam still ignores it. Busy.", library.ErrorMessage);
    }

    [Fact]
    public async Task AnUnappraisedGameStaysDismissedWhileSteamWillNotUnignoreIt()
    {
        test.Ignored.Add(1);
        IGameEntry game = await Open();
        Refuse();

        await game.ToggleDismissCommand.ExecuteAsync(null);

        Assert.True(game.IsDismissed);
        Assert.Equal("Alpha: Still dismissed. Busy.", library.ErrorMessage);
    }

    [Fact]
    public async Task DismissedGamesAreNotRecommended()
    {
        test.Ignored.Add(1);
        IGameEntry game = await Open();

        Assert.True(((IRecommendationHost)library).IsExcluded(game.AppId));
    }

    [Fact]
    public async Task MovingBetweenDislikeAndHateAsksSteamOnce()
    {
        IGameEntry game = await Open();

        await Appraise(game, "Hate");
        await Appraise(game, "Dislike");

        Assert.True(game.IsIgnored);
        test.Account.Verify(x => x.SetIgnored(It.IsAny<WebSignIn>(), It.IsAny<uint>(), It.IsAny<bool>(), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Theory]
    [InlineData("Love")]
    [InlineData(null)]
    public async Task AnAppraisalChangedWhileSteamIsBeingAskedIsFollowedAfterwards(string? appraisal)
    {
        TaskCompletionSource ignoring = new();
        test.Account.Setup(x => x.SetIgnored(test.Web, 1, true, It.IsAny<CancellationToken>())).Returns(ignoring.Task);
        IGameEntry game = await Open();
        Task first = Appraise(game, "Hate");

        await Appraise(game, appraisal);
        test.Account.Verify(x => x.SetIgnored(test.Web, 1, false, It.IsAny<CancellationToken>()), Times.Never);
        ignoring.SetResult();
        await first;

        test.Account.Verify(x => x.SetIgnored(test.Web, 1, false, It.IsAny<CancellationToken>()), Times.Once);
        Assert.False(game.IsIgnored);
    }

    [Fact]
    public async Task ARefusedUnignoreKeepsTheAppraisalAndSaysSo()
    {
        Refuse();
        test.Ignored.Add(1);
        test.Appraisals[1] = Appraisal.Dislike;
        IGameEntry game = await Open();

        await Appraise(game, "Love");

        Assert.Equal(Appraisal.Love, game.Appraisal);
        Assert.True(game.IsIgnored);
        Assert.Equal("Alpha: Saved, but still ignored. Busy.", library.ErrorMessage);
    }

    [Fact]
    public async Task ARefusedIgnoreStillKeepsTheAppraisal()
    {
        Refuse();
        IGameEntry game = await Open();

        await Appraise(game, "Hate");

        Assert.Equal(Appraisal.Hate, game.Appraisal);
        Assert.False(game.IsIgnored);
        Assert.Equal("Alpha: Appraised, but not ignored. Busy.", library.ErrorMessage);
    }

    [Theory]
    [InlineData("Dislike", "Alpha: Appraised, but not ignored, as Steam cannot be changed yet.")]
    [InlineData("Love", "Alpha: Saved, but it may still be ignored, as Steam cannot be changed yet.")]
    public async Task WithoutAWebSignInTheAppraisalIsKeptAndTheUserToldWhatWasNotDone(string appraisal, string message)
    {
        test.Resumes(new() { Games = [new() { AppId = 1, Name = "Alpha" }] });
        await library.Open(test.Session);
        library.Show(TestOwnership.InLibrary);
        IGameEntry game = library.Games[0];

        await Appraise(game, appraisal);

        Assert.Equal(appraisal, game.AppraisalText);
        Assert.StartsWith(message, library.ErrorMessage);
        VerifyNothingChanged();
    }

    [Fact]
    public async Task AnAppraisalThatCannotBeSavedIgnoresNothing()
    {
        test.AppraisalStore.Setup(x => x.Set(It.IsAny<string>(), It.IsAny<uint>(), It.IsAny<Appraisal?>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new IOException("Disk full."));
        IGameEntry game = await Open();

        await Appraise(game, "Hate");

        VerifyNothingChanged();
    }

    [Fact]
    public async Task WhatIsOnlyReadChangesNeitherSteamNorTheAppraisals()
    {
        test.Add(2, "Beta");
        test.Add(3, "Gamma");
        test.Appraisals[1] = Appraisal.Hate;
        test.Appraisals[3] = Appraisal.Love;
        test.Ignored.AddRange([2, 3]);

        await Open();
        await library.RefreshCommand.ExecuteAsync(null);

        VerifyNothingChanged();
        test.AppraisalStore.Verify(x => x.Set(It.IsAny<string>(), It.IsAny<uint>(), It.IsAny<Appraisal?>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task SigningOutWhileTheAppraisalIsSavedIgnoresNothing()
    {
        TaskCompletionSource saving = new();
        test.AppraisalStore.Setup(x => x.Set(It.IsAny<string>(), It.IsAny<uint>(), It.IsAny<Appraisal?>(), It.IsAny<CancellationToken>()))
            .Returns(saving.Task);
        IGameEntry game = await Open();
        Task appraising = Appraise(game, "Hate");

        library.Close();
        saving.SetResult();
        await appraising;

        VerifyNothingChanged();
    }

    private async Task<IGameEntry> Open()
    {
        test.Resumes(test.SignIn(new OwnedGame { AppId = 1, Name = "Alpha" }));
        await library.Open(test.Session);
        return library.Games.Single(x => x.AppId == 1);
    }

    private Task Appraise(IGameEntry game, string? appraisal)
        => game.AppraiseCommand.ExecuteAsync(appraisal is null ? null : Enum.Parse<Appraisal>(appraisal));

    private void Refuse()
        => test.Account.Setup(x => x.SetIgnored(It.IsAny<WebSignIn>(), It.IsAny<uint>(), It.IsAny<bool>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new SteamStoreException("Busy."));

    private void VerifyNothingChanged()
        => test.Account.Verify(x => x.SetIgnored(It.IsAny<WebSignIn>(), It.IsAny<uint>(), It.IsAny<bool>(), It.IsAny<CancellationToken>()), Times.Never);
}
