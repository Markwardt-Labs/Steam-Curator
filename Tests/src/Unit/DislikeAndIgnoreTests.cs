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
        library.ShowCommand.Execute(GameList.Ignored);
        Assert.Equal([game], library.Games);
    }

    [Theory]
    [InlineData("Favorite")]
    [InlineData("Love")]
    [InlineData("Like")]
    [InlineData(null)]
    public async Task OtherAppraisalsLeaveSteamAlone(string? appraisal)
    {
        IGameEntry game = await Open();

        await Appraise(game, appraisal);

        VerifyNothingIgnored();
        Assert.False(game.IsIgnored);
    }

    [Fact]
    public async Task ChangingTheAppraisalLaterDoesNotUnignore()
    {
        IGameEntry game = await Open();
        await Appraise(game, "Hate");

        await Appraise(game, "Dislike");
        await Appraise(game, "Love");
        await Appraise(game, null);

        Assert.True(game.IsIgnored);
        test.Account.Verify(x => x.SetIgnored(It.IsAny<WebSignIn>(), It.IsAny<uint>(), It.IsAny<bool>(), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task IgnoringAnUnappraisedGameAppraisesItDislike()
    {
        IGameEntry game = await Open();

        await game.ToggleIgnoreCommand.ExecuteAsync(null);

        test.AppraisalStore.Verify(x => x.Set("user", 1, Appraisal.Dislike, It.IsAny<CancellationToken>()), Times.Once);
        Assert.Equal(Appraisal.Dislike, game.Appraisal);
        test.Account.Verify(x => x.SetIgnored(test.Web, 1, true, It.IsAny<CancellationToken>()), Times.Once);

        await game.ToggleIgnoreCommand.ExecuteAsync(null);

        Assert.False(game.IsIgnored);
        Assert.Equal(Appraisal.Dislike, game.Appraisal);
        test.AppraisalStore.Verify(x => x.Set(It.IsAny<string>(), It.IsAny<uint>(), It.IsAny<Appraisal?>(), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Theory]
    [InlineData("Hate")]
    [InlineData("Favorite")]
    public async Task IgnoringKeepsAnAppraisalAlreadyGiven(string name)
    {
        Appraisal appraisal = Enum.Parse<Appraisal>(name);
        test.Appraisals[1] = appraisal;
        IGameEntry game = await Open();

        await game.ToggleIgnoreCommand.ExecuteAsync(null);

        Assert.True(game.IsIgnored);
        Assert.Equal(appraisal, game.Appraisal);
        VerifyNothingAppraised();
    }

    [Fact]
    public async Task ARefusedIgnoreAppraisesNothing()
    {
        Refuse();
        IGameEntry game = await Open();

        await game.ToggleIgnoreCommand.ExecuteAsync(null);

        Assert.Null(game.Appraisal);
        Assert.Equal("Alpha: Busy.", library.ErrorMessage);
        VerifyNothingAppraised();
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

    [Fact]
    public async Task WithoutAWebSignInTheAppraisalIsKeptAndTheUserToldItIsNotIgnored()
    {
        test.Resumes(new() { Games = [new() { AppId = 1, Name = "Alpha" }] });
        await library.Open(test.Session);
        IGameEntry game = library.Games[0];

        await Appraise(game, "Dislike");

        Assert.Equal(Appraisal.Dislike, game.Appraisal);
        Assert.StartsWith("Alpha: Appraised, but not ignored", library.ErrorMessage);
        VerifyNothingIgnored();
    }

    [Fact]
    public async Task AnAppraisalThatCannotBeSavedIgnoresNothing()
    {
        test.AppraisalStore.Setup(x => x.Set(It.IsAny<string>(), It.IsAny<uint>(), It.IsAny<Appraisal?>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new IOException("Disk full."));
        IGameEntry game = await Open();

        await Appraise(game, "Hate");

        VerifyNothingIgnored();
    }

    [Fact]
    public async Task UnreadableAppraisalsAreNotWrittenToByIgnoring()
    {
        test.AppraisalStore.Setup(x => x.Load("user", It.IsAny<CancellationToken>())).ThrowsAsync(new InvalidDataException("Damaged."));
        IGameEntry game = await Open();

        await game.ToggleIgnoreCommand.ExecuteAsync(null);

        Assert.True(game.IsIgnored);
        VerifyNothingAppraised();
    }

    [Fact]
    public async Task WhatIsOnlyReadChangesNeitherSteamNorTheAppraisals()
    {
        test.Add(2, "Beta");
        test.Appraisals[1] = Appraisal.Hate;
        test.Ignored.Add(2);

        await Open();
        await library.RefreshCommand.ExecuteAsync(null);

        VerifyNothingIgnored();
        VerifyNothingAppraised();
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

        VerifyNothingIgnored();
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

    private void VerifyNothingIgnored()
        => test.Account.Verify(x => x.SetIgnored(It.IsAny<WebSignIn>(), It.IsAny<uint>(), It.IsAny<bool>(), It.IsAny<CancellationToken>()), Times.Never);

    private void VerifyNothingAppraised()
        => test.AppraisalStore.Verify(x => x.Set(It.IsAny<string>(), It.IsAny<uint>(), It.IsAny<Appraisal?>(), It.IsAny<CancellationToken>()), Times.Never);
}
