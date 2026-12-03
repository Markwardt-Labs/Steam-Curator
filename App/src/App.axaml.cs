namespace Markwardt.SteamCurator;

/// <summary>The Avalonia application, which composes the object graph.</summary>
internal sealed partial class App : Application
{
    /// <inheritdoc />
    public override void Initialize()
        => AvaloniaXamlLoader.Load(this);

    /// <inheritdoc />
    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            // LocalApplicationData does not roam: a session belongs to the machine it was made on.
            string data = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData, Environment.SpecialFolderOption.DoNotVerify);
            MainViewModel viewModel = new(new SteamLibrary(), new SteamGuardPrompt(new UiDispatcher()), new SessionStore(Path.Combine(data, "SteamCurator")));
            desktop.MainWindow = new MainWindow { DataContext = viewModel };
            desktop.ShutdownRequested += (_, _) => viewModel.CancelCommand.Execute(null);

            // Posted, so that the automatic sign in starts once the dispatcher is running.
            Dispatcher.UIThread.Post(() => viewModel.ResumeCommand.Execute(null));
        }

        base.OnFrameworkInitializationCompleted();
    }
}
