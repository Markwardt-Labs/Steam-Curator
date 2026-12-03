namespace Markwardt.SteamCurator.Tests;

public sealed class MainViewModelTests
{
    private readonly Mock<ISteamLibrary> library = new();
    private readonly Mock<ISteamGuardPrompt> guard = new();
    private readonly Mock<ISessionStore> store = new();
    private readonly SteamSession session = new() { AccountName = "saved", RefreshToken = "token" };
    private readonly MainViewModel viewModel;

    public MainViewModelTests()
        => viewModel = new(library.Object, guard.Object, store.Object) { Username = " user ", Password = "secret" };

    [Theory]
    [InlineData("", "secret")]
    [InlineData("  ", "secret")]
    [InlineData("user", "")]
    public void SignInRequiresBothCredentials(string username, string password)
    {
        viewModel.Username = username;
        viewModel.Password = password;

        Assert.False(viewModel.SignInCommand.CanExecute(null));
    }

    [Fact]
    public async Task SignInListsGamesAndForgetsThePassword()
    {
        Returns().ReturnsAsync(Result(Game("Alpha"), Game("Beta")));

        await viewModel.SignInCommand.ExecuteAsync(null);

        Assert.True(viewModel.IsSignedIn);
        Assert.False(viewModel.IsBusy);
        Assert.Empty(viewModel.Password);
        Assert.Equal("2 games", viewModel.Summary);
        library.Verify(x => x.SignIn("user", "secret", guard.Object, It.IsAny<IProgress<string>>(), It.IsAny<CancellationToken>()));
        guard.Verify(x => x.Reset());
    }

    [Fact]
    public async Task FilterMatchesNamesIgnoringCase()
    {
        Returns().ReturnsAsync(Result(Game("Alpha"), Game("Beta")));
        await viewModel.SignInCommand.ExecuteAsync(null);

        viewModel.Filter = "ALP";

        Assert.Equal(["Alpha"], viewModel.Games.Select(x => x.Name));
        Assert.Equal("1 of 2 games", viewModel.Summary);
    }

    [Fact]
    public async Task SignOutDiscardsGamesAndTheSavedSession()
    {
        Returns().ReturnsAsync(Result(Game("Alpha")));
        await viewModel.SignInCommand.ExecuteAsync(null);

        await viewModel.SignOutCommand.ExecuteAsync(null);

        Assert.False(viewModel.IsSignedIn);
        Assert.Empty(viewModel.Games);
        Assert.Empty(viewModel.Username);
        Assert.Null(viewModel.SavedAccountName);
        store.Verify(x => x.Delete(It.IsAny<CancellationToken>()));
    }

    [Fact]
    public async Task SteamFailureIsShownAndKeepsThePassword()
    {
        Returns().ThrowsAsync(new SteamLibraryException("Nope."));

        await viewModel.SignInCommand.ExecuteAsync(null);

        Assert.Equal("Nope.", viewModel.ErrorMessage);
        Assert.Equal("secret", viewModel.Password);
        Assert.False(viewModel.IsSignedIn);
        Assert.False(viewModel.IsBusy);
    }

    [Fact]
    public async Task UnexpectedFailureIsShown()
    {
        Returns().ThrowsAsync(new InvalidOperationException("boom"));

        await viewModel.SignInCommand.ExecuteAsync(null);

        Assert.Equal("Unexpected error: boom", viewModel.ErrorMessage);
    }

    [Fact]
    public async Task CancelAbandonsSignInWithoutAnError()
    {
        Returns().Returns(async (string _, string _, IAuthenticator _, IProgress<string>? _, CancellationToken cancellation) =>
        {
            await Task.Delay(Timeout.Infinite, cancellation);
            return Result();
        });
        Task signIn = viewModel.SignInCommand.ExecuteAsync(null);
        Assert.True(viewModel.IsBusy);

        viewModel.CancelCommand.Execute(null);
        await signIn;

        Assert.False(viewModel.IsBusy);
        Assert.Null(viewModel.ErrorMessage);
    }

    [Fact]
    public async Task SignInSavesTheSession()
    {
        Returns().ReturnsAsync(Result(Game("Alpha")));

        await viewModel.SignInCommand.ExecuteAsync(null);

        store.Verify(x => x.Save(session, It.IsAny<CancellationToken>()));
        Assert.Equal("saved", viewModel.SavedAccountName);
        Assert.Null(viewModel.Warning);
    }

    [Fact]
    public async Task FailedSignInSavesNothing()
    {
        Returns().ThrowsAsync(new SteamLibraryException("Nope."));

        await viewModel.SignInCommand.ExecuteAsync(null);

        store.Verify(x => x.Save(It.IsAny<SteamSession>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task FailingToSaveStillListsTheGamesAndWarns()
    {
        Returns().ReturnsAsync(Result(Game("Alpha")));
        store.Setup(x => x.Save(It.IsAny<SteamSession>(), It.IsAny<CancellationToken>())).ThrowsAsync(new IOException("disk full"));

        await viewModel.SignInCommand.ExecuteAsync(null);

        Assert.True(viewModel.IsSignedIn);
        Assert.Equal("Your sign in could not be saved: disk full", viewModel.Warning);
        Assert.Null(viewModel.SavedAccountName);
    }

    [Fact]
    public async Task ResumeListsGamesWithoutAPassword()
    {
        Saved();
        Resumes().ReturnsAsync([Game("Alpha")]);

        await viewModel.ResumeCommand.ExecuteAsync(null);

        Assert.True(viewModel.IsSignedIn);
        Assert.Equal("saved", viewModel.Username);
        Assert.Equal(["Alpha"], viewModel.Games.Select(x => x.Name));
    }

    [Fact]
    public async Task ResumeWithoutASavedSessionDoesNothing()
    {
        await viewModel.ResumeCommand.ExecuteAsync(null);

        Assert.False(viewModel.IsSignedIn);
        Assert.False(viewModel.IsBusy);
        Assert.Null(viewModel.ErrorMessage);
        library.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task RejectedSessionIsDeleted()
    {
        Saved();
        Resumes().ThrowsAsync(new SteamLibraryException("Expired.", isSessionRejected: true));

        await viewModel.ResumeCommand.ExecuteAsync(null);

        store.Verify(x => x.Delete(It.IsAny<CancellationToken>()));
        Assert.Null(viewModel.SavedAccountName);
        Assert.Equal("Expired.", viewModel.ErrorMessage);
    }

    [Fact]
    public async Task OtherResumeFailuresKeepTheSession()
    {
        Saved();
        Resumes().ThrowsAsync(new SteamLibraryException("Offline."));

        await viewModel.ResumeCommand.ExecuteAsync(null);

        store.Verify(x => x.Delete(It.IsAny<CancellationToken>()), Times.Never);
        Assert.Equal("saved", viewModel.SavedAccountName);
        Assert.Equal("Offline.", viewModel.ErrorMessage);
    }

    [Fact]
    public async Task CancelingResumeKeepsTheSessionAndBlocksOtherCommandsMeanwhile()
    {
        Saved();
        Resumes().Returns(async (SteamSession _, IProgress<string>? _, CancellationToken cancellation) =>
        {
            await Task.Delay(Timeout.Infinite, cancellation);
            return [];
        });
        Task resume = viewModel.ResumeCommand.ExecuteAsync(null);
        Assert.False(viewModel.SignInCommand.CanExecute(null));
        Assert.False(viewModel.SignOutCommand.CanExecute(null));

        viewModel.CancelCommand.Execute(null);
        await resume;

        store.Verify(x => x.Delete(It.IsAny<CancellationToken>()), Times.Never);
        Assert.Equal("saved", viewModel.SavedAccountName);
        Assert.Null(viewModel.ErrorMessage);
        Assert.True(viewModel.SignInCommand.CanExecute(null));
    }

    [Fact]
    public async Task FailingToDeleteOnSignOutIsReported()
    {
        store.Setup(x => x.Delete(It.IsAny<CancellationToken>())).ThrowsAsync(new IOException("locked"));

        await viewModel.SignOutCommand.ExecuteAsync(null);

        Assert.Equal("Your saved sign in could not be removed: locked", viewModel.ErrorMessage);
        Assert.False(viewModel.IsSignedIn);
    }

    private void Saved()
        => store.Setup(x => x.Load(It.IsAny<CancellationToken>())).ReturnsAsync(session);

    private SteamSignIn Result(params OwnedGame[] games)
        => new() { Session = session, Games = games };

    private ISetup<ISteamLibrary, Task<IReadOnlyList<OwnedGame>>> Resumes()
        => library.Setup(x => x.Resume(session, It.IsAny<IProgress<string>>(), It.IsAny<CancellationToken>()));

    private ISetup<ISteamLibrary, Task<SteamSignIn>> Returns()
        => library.Setup(x => x.SignIn(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<IAuthenticator>(), It.IsAny<IProgress<string>>(), It.IsAny<CancellationToken>()));

    private OwnedGame Game(string name)
        => new() { AppId = 1, Name = name };
}
