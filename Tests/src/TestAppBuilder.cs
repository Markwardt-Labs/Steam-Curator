[assembly: AvaloniaTestApplication(typeof(TestAppBuilder))]

namespace Markwardt.SteamCurator.Tests;

/// <summary>Configures the application to run without a display.</summary>
public sealed class TestAppBuilder
{
    /// <summary>Configures Avalonia for headless tests.</summary>
    /// <returns>The configured builder.</returns>
    public static AppBuilder BuildAvaloniaApp()
        => AppBuilder.Configure<App>().UseHeadless(new AvaloniaHeadlessPlatformOptions());
}
