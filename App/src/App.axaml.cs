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
            MainViewModel viewModel = new(new SteamLibrary(), new SteamGuardPrompt(new UiDispatcher()));
            desktop.MainWindow = new MainWindow { DataContext = viewModel };
            desktop.ShutdownRequested += (_, _) => viewModel.SignInCommand.Cancel();
        }

        base.OnFrameworkInitializationCompleted();
    }
}
