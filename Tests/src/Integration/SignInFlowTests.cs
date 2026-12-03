namespace Markwardt.SteamCurator.Tests;

public sealed class SignInFlowTests
{
    [AvaloniaFact]
    public void SigningInWithASteamGuardCodeListsTheGames()
    {
        string? received = null;
        Mock<ISteamLibrary> library = new();
        library
            .Setup(x => x.SignIn("user", "secret", It.IsAny<IAuthenticator>(), It.IsAny<IProgress<string>>(), It.IsAny<CancellationToken>()))
            .Returns(async (string _, string _, IAuthenticator authenticator, IProgress<string>? _, CancellationToken _) =>
            {
                received = await authenticator.GetDeviceCodeAsync(false);
                return new SteamSignIn
                {
                    Session = new() { AccountName = "user", RefreshToken = "token" },
                    Games = [new() { AppId = 1, Name = "Alpha", Playtime = TimeSpan.FromHours(2) }]
                };
            });

        TestLibrary lists = new();
        MainWindow window = new() { DataContext = new MainViewModel(library.Object, new SteamGuardPrompt(new UiDispatcher()), Mock.Of<ISessionStore>(), lists.Create()) };
        window.Show();

        Type(window, "UsernameBox", "user");
        Type(window, "PasswordBox", "secret");
        window.KeyPressQwerty(PhysicalKey.Enter, RawInputModifiers.None);
        Dispatcher.UIThread.RunJobs();

        Assert.True(Find<TextBox>(window, "CodeBox").IsEffectivelyVisible);
        Type(window, "CodeBox", "AB12C");
        window.KeyPressQwerty(PhysicalKey.Enter, RawInputModifiers.None);
        Dispatcher.UIThread.RunJobs();

        Assert.Equal("AB12C", received);
        LibraryView view = Find<LibraryView>(window, "Lists");
        ListBox games = view.FindControl<ListBox>("Games")!;
        Assert.True(games.IsEffectivelyVisible);
        Assert.Contains(games.GetVisualDescendants().OfType<TextBlock>(), x => x.Text == "Alpha");
        Assert.Contains(games.GetVisualDescendants().OfType<TextBlock>(), x => x.Text == "2.0 h");
        Assert.Equal("1 game", view.FindControl<TextBlock>("SummaryText")!.Text);
        window.Close();
    }

    [AvaloniaFact]
    public void ASavedAccountNameIsShownWithItsUnderscores()
    {
        SteamSession session = new() { AccountName = "some_user_name", RefreshToken = "token" };
        Mock<ISessionStore> store = new();
        store.Setup(x => x.Load(It.IsAny<CancellationToken>())).ReturnsAsync(session);
        Mock<ISteamLibrary> library = new();
        library
            .Setup(x => x.Resume(session, It.IsAny<IProgress<string>>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new SteamLibraryException("Offline."));
        MainViewModel viewModel = new(library.Object, new SteamGuardPrompt(new UiDispatcher()), store.Object, new TestLibrary().Create());
        MainWindow window = new() { DataContext = viewModel };
        window.Show();

        viewModel.ResumeCommand.Execute(null);
        Dispatcher.UIThread.RunJobs();

        Button resume = Find<Button>(window, "ResumeButton");
        Assert.True(resume.IsEffectivelyVisible);
        Assert.Equal("Continue as some_user_name", Assert.IsType<TextBlock>(resume.Content).Text);
        Assert.True(Find<Button>(window, "ForgetButton").IsEffectivelyVisible);
        window.Close();
    }

    private void Type(Window window, string name, string text)
    {
        Find<TextBox>(window, name).Focus();
        window.KeyTextInput(text);
        Dispatcher.UIThread.RunJobs();
    }

    private T Find<T>(Window window, string name)
        where T : Control
        => window.FindControl<T>(name)!;
}
