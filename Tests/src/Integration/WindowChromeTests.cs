namespace Markwardt.SteamCurator.Tests;

public sealed class WindowChromeTests
{
    [AvaloniaFact]
    public void TheSystemTitleBarIsReplaced()
    {
        MainWindow window = Open();

        Assert.Equal(WindowDecorations.None, window.WindowDecorations);
        Assert.True(window.FindControl<TitleBar>("Caption")!.IsEffectivelyVisible);
        window.Close();
    }

    [AvaloniaFact]
    public void EveryCaptionButtonShowsAnIcon()
    {
        MainWindow window = Open();
        TitleBar caption = window.FindControl<TitleBar>("Caption")!;

        foreach (string name in new[] { "MinimizeButton", "MaximizeButton", "CloseButton" })
        {
            Assert.Contains(
                caption.FindControl<Button>(name)!.GetVisualDescendants().OfType<Avalonia.Controls.Shapes.Path>(),
                x => x.IsEffectivelyVisible && x.Stroke is not null && x.Bounds.Width > 0);
        }

        window.Close();
    }

    [AvaloniaFact]
    public void MaximizeButtonTogglesTheWindowAndItsChrome()
    {
        MainWindow window = Open();
        AssertChrome(window, false);

        Click(window, "MaximizeButton");
        Assert.Equal(WindowState.Maximized, window.WindowState);
        AssertChrome(window, true);

        Click(window, "MaximizeButton");
        Assert.Equal(WindowState.Normal, window.WindowState);
        AssertChrome(window, false);
        window.Close();
    }

    [AvaloniaFact]
    public void MinimizeButtonMinimizes()
    {
        MainWindow window = Open();

        Click(window, "MinimizeButton");

        Assert.Equal(WindowState.Minimized, window.WindowState);
        window.Close();
    }

    [AvaloniaFact]
    public void CloseButtonCloses()
    {
        MainWindow window = Open();
        bool isClosed = false;
        window.Closed += (_, _) => isClosed = true;

        Click(window, "CloseButton");

        Assert.True(isClosed);
    }

    private MainWindow Open()
    {
        MainWindow window = new()
        {
            DataContext = new MainViewModel(Mock.Of<ISteamLibrary>(), new SteamGuardPrompt(new UiDispatcher()), Mock.Of<ISessionStore>(), new TestLibrary().Create())
        };
        window.Show();
        Dispatcher.UIThread.RunJobs();
        return window;
    }

    private void Click(MainWindow window, string name)
    {
        window.FindControl<TitleBar>("Caption")!.FindControl<Button>(name)!.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Dispatcher.UIThread.RunJobs();
    }

    private void AssertChrome(MainWindow window, bool isMaximized)
    {
        TitleBar caption = window.FindControl<TitleBar>("Caption")!;
        Assert.Equal(!isMaximized, window.FindControl<ResizeGrips>("Grips")!.IsVisible);
        Assert.Equal(new Thickness(isMaximized ? 0 : 1), window.FindControl<Border>("Frame")!.BorderThickness);
        Assert.Equal(isMaximized, caption.FindControl<Avalonia.Controls.Shapes.Path>("RestoreIcon")!.IsVisible);
        Assert.Equal(!isMaximized, caption.FindControl<Avalonia.Controls.Shapes.Path>("MaximizeIcon")!.IsVisible);
    }
}
