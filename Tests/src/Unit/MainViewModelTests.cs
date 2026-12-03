namespace Markwardt.SteamCurator.Tests;

public sealed class MainViewModelTests
{
    private readonly Mock<ISteamLibrary> library = new();
    private readonly Mock<ISteamGuardPrompt> guard = new();
    private readonly Mock<ISessionStore> store = new();
    private readonly SteamSession session = new() { AccountName = "saved", RefreshToken = "token" };
    private readonly Mock<ILibraryViewModel> lists = new();
    private readonly MainViewModel viewModel;

    public MainViewModelTests()
        => viewModel = new(library.Object, guard.Object, store.Object, lists.Object) { Username = " user ", Password = "secret" };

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
    public async Task SignInOpensTheLibraryAndForgetsThePassword()
    {
        SteamSignIn result = Result(Game("Alpha"));
        Returns().ReturnsAsync(result);

        await viewModel.SignInCommand.ExecuteAsync(null);

        Assert.True(viewModel.IsSignedIn);
        Assert.False(viewModel.IsBusy);
        Assert.Empty(viewModel.Password);
        lists.Verify(x => x.Open(session, result));
        library.Verify(x => x.SignIn("user", "secret", guard.Object, It.IsAny<IProgress<string>>(), It.IsAny<CancellationToken>()));
        guard.Verify(x => x.Reset());
    }

    [Fact]
    public async Task SignOutClosesTheLibraryAndDeletesTheSavedSession()
    {
        Returns().ReturnsAsync(Result(Game("Alpha")));
        await viewModel.SignInCommand.ExecuteAsync(null);

        await viewModel.SignOutCommand.ExecuteAsync(null);

        Assert.False(viewModel.IsSignedIn);
        Assert.Empty(viewModel.Username);
        Assert.Null(viewModel.SavedAccountName);
        lists.Verify(x => x.Close());
        store.Verify(x => x.Delete(It.IsAny<CancellationToken>()));
    }

    [Fact]
    public async Task ASessionRejectedWhileRefreshingSignsOut()
    {
        Returns().ReturnsAsync(Result());
        await viewModel.SignInCommand.ExecuteAsync(null);

        lists.Raise(x => x.SessionRejected += null, "Expired.");

        Assert.False(viewModel.IsSignedIn);
        Assert.Equal("Expired.", viewModel.ErrorMessage);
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
    public async Task FailingToSaveStillOpensTheLibraryAndWarns()
    {
        Returns().ReturnsAsync(Result(Game("Alpha")));
        store.Setup(x => x.Save(It.IsAny<SteamSession>(), It.IsAny<CancellationToken>())).ThrowsAsync(new IOException("disk full"));

        await viewModel.SignInCommand.ExecuteAsync(null);

        Assert.True(viewModel.IsSignedIn);
        Assert.Equal("Your sign in could not be saved: disk full", viewModel.Warning);
        Assert.Null(viewModel.SavedAccountName);
    }

    [Fact]
    public async Task ResumeOpensTheLibraryWithoutAPassword()
    {
        Saved();
        SteamSignIn result = Result(Game("Alpha"));
        Resumes().ReturnsAsync(result);

        await viewModel.ResumeCommand.ExecuteAsync(null);

        Assert.True(viewModel.IsSignedIn);
        Assert.Equal("saved", viewModel.Username);
        lists.Verify(x => x.Open(session, result));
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
            return Result();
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

    private ISetup<ISteamLibrary, Task<SteamSignIn>> Resumes()
        => library.Setup(x => x.Resume(session, It.IsAny<IProgress<string>>(), It.IsAny<CancellationToken>()));

    private ISetup<ISteamLibrary, Task<SteamSignIn>> Returns()
        => library.Setup(x => x.SignIn(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<IAuthenticator>(), It.IsAny<IProgress<string>>(), It.IsAny<CancellationToken>()));

    private OwnedGame Game(string name)
        => new() { AppId = 1, Name = name };
}
