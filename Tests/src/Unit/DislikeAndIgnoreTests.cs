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
    [InlineData(null)]
    public async Task AppraisingAnIgnoredGameLikeOrHigherOrNotAtAllUnignoresIt(string? appraisal)
    {
        test.Ignored.Add(1);
        IGameEntry game = await Open();

        await Appraise(game, appraisal);

        test.Account.Verify(x => x.SetIgnored(test.Web, 1, false, It.IsAny<CancellationToken>()), Times.Once);
        Assert.False(game.IsIgnored);
        Assert.Equal(appraisal, game.Appraisal?.ToString());
        Assert.Null(library.ErrorMessage);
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
