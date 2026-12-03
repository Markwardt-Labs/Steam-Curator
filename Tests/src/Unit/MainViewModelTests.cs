namespace Markwardt.SteamCurator.Tests;

public sealed class MainViewModelTests
{
    private readonly Mock<ISteamLibrary> library = new();
    private readonly Mock<ISteamGuardPrompt> guard = new();
    private readonly MainViewModel viewModel;

    public MainViewModelTests()
        => viewModel = new(library.Object, guard.Object) { Username = " user ", Password = "secret" };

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
        Returns().ReturnsAsync([Game("Alpha"), Game("Beta")]);

        await viewModel.SignInCommand.ExecuteAsync(null);

        Assert.True(viewModel.IsSignedIn);
        Assert.False(viewModel.IsBusy);
        Assert.Empty(viewModel.Password);
        Assert.Equal("2 games", viewModel.Summary);
        library.Verify(x => x.GetOwnedGames("user", "secret", guard.Object, It.IsAny<IProgress<string>>(), It.IsAny<CancellationToken>()));
        guard.Verify(x => x.Reset());
    }

    [Fact]
    public async Task FilterMatchesNamesIgnoringCase()
    {
        Returns().ReturnsAsync([Game("Alpha"), Game("Beta")]);
        await viewModel.SignInCommand.ExecuteAsync(null);

        viewModel.Filter = "ALP";

        Assert.Equal(["Alpha"], viewModel.Games.Select(x => x.Name));
        Assert.Equal("1 of 2 games", viewModel.Summary);
    }

    [Fact]
    public async Task SignOutDiscardsGames()
    {
        Returns().ReturnsAsync([Game("Alpha")]);
        await viewModel.SignInCommand.ExecuteAsync(null);

        viewModel.SignOutCommand.Execute(null);

        Assert.False(viewModel.IsSignedIn);
        Assert.Empty(viewModel.Games);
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
            return [];
        });
        Task signIn = viewModel.SignInCommand.ExecuteAsync(null);
        Assert.True(viewModel.IsBusy);

        viewModel.CancelCommand.Execute(null);
        await signIn;

        Assert.False(viewModel.IsBusy);
        Assert.Null(viewModel.ErrorMessage);
    }

    private ISetup<ISteamLibrary, Task<IReadOnlyList<OwnedGame>>> Returns()
        => library.Setup(x => x.GetOwnedGames(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<IAuthenticator>(), It.IsAny<IProgress<string>>(), It.IsAny<CancellationToken>()));

    private OwnedGame Game(string name)
        => new() { AppId = 1, Name = name };
}
