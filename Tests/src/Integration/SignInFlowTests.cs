namespace Markwardt.SteamCurator.Tests;

public sealed class SignInFlowTests
{
    [AvaloniaFact]
    public void SigningInWithASteamGuardCodeListsTheGames()
    {
        string? received = null;
        Mock<ISteamLibrary> library = new();
        library
            .Setup(x => x.GetOwnedGames("user", "secret", It.IsAny<IAuthenticator>(), It.IsAny<IProgress<string>>(), It.IsAny<CancellationToken>()))
            .Returns(async (string _, string _, IAuthenticator authenticator, IProgress<string>? _, CancellationToken _) =>
            {
                received = await authenticator.GetDeviceCodeAsync(false);
                return [new OwnedGame { AppId = 1, Name = "Alpha", Playtime = TimeSpan.FromHours(2) }];
            });

        MainWindow window = new() { DataContext = new MainViewModel(library.Object, new SteamGuardPrompt(new UiDispatcher())) };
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
        ListBox games = Find<ListBox>(window, "GameList");
        Assert.True(games.IsEffectivelyVisible);
        Assert.Contains(games.GetVisualDescendants().OfType<TextBlock>(), x => x.Text == "Alpha");
        Assert.Contains(games.GetVisualDescendants().OfType<TextBlock>(), x => x.Text == "2.0 h");
        Assert.Equal("1 game", Find<TextBlock>(window, "SummaryText").Text);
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
