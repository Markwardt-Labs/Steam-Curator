namespace Markwardt.SteamCurator.Tests;

public sealed class ScrollBarTests
{
    [AvaloniaTheory]
    [InlineData(Orientation.Vertical)]
    [InlineData(Orientation.Horizontal)]
    public void TheBarIsASlimRailWithAGrabbableHandleAndNoArrows(Orientation orientation)
    {
        (Window window, _, ScrollBar bar) = Open(orientation);

        Thumb handle = Handle(bar);
        bool isVertical = orientation == Orientation.Vertical;

        Assert.Equal(12, isVertical ? bar.Bounds.Width : bar.Bounds.Height);
        Assert.Equal(12, isVertical ? handle.Bounds.Width : handle.Bounds.Height);
        Assert.Equal(40, isVertical ? handle.Bounds.Height : handle.Bounds.Width);
        Assert.Equal(["PART_PageDownButton", "PART_PageUpButton"], bar.GetVisualDescendants().OfType<RepeatButton>().Select(x => x.Name).Order());
        window.Close();
    }

    [AvaloniaTheory]
    [InlineData(Orientation.Vertical)]
    [InlineData(Orientation.Horizontal)]
    public void TheHandleDragsAndTheRailPages(Orientation orientation)
    {
        (Window window, ScrollViewer scroller, ScrollBar bar) = Open(orientation);
        bool isVertical = orientation == Orientation.Vertical;
        Vector along = isVertical ? new(0, 1) : new(1, 0);
        Point Place(Control control) => control.TranslatePoint(new(control.Bounds.Width / 2, control.Bounds.Height / 2), window)!.Value;
        double Offset() => isVertical ? scroller.Offset.Y : scroller.Offset.X;

        Point start = Place(Handle(bar));
        Point end = start + (along * 50);
        window.MouseDown(start, MouseButton.Left);
        window.MouseMove(end, RawInputModifiers.LeftMouseButton);
        window.MouseUp(end, MouseButton.Left);
        Dispatcher.UIThread.RunJobs();
        double dragged = Offset();

        Assert.True(dragged > 0);

        Point rail = Place(bar) + (along * 100);
        window.MouseDown(rail, MouseButton.Left);
        window.MouseUp(rail, MouseButton.Left);
        Dispatcher.UIThread.RunJobs();

        Assert.True(Offset() > dragged);
        window.Close();
    }

    private static (Window Window, ScrollViewer Scroller, ScrollBar Bar) Open(Orientation orientation)
    {
        bool isVertical = orientation == Orientation.Vertical;
        ScrollViewer scroller = new()
        {
            HorizontalScrollBarVisibility = isVertical ? ScrollBarVisibility.Disabled : ScrollBarVisibility.Auto,
            VerticalScrollBarVisibility = isVertical ? ScrollBarVisibility.Auto : ScrollBarVisibility.Disabled,
            Content = new Border { Width = isVertical ? 100 : 20000, Height = isVertical ? 20000 : 100 },
        };
        Window window = new() { Width = 300, Height = 300, Content = scroller };
        window.Show();
        Dispatcher.UIThread.RunJobs();

        return (window, scroller, scroller.GetVisualDescendants().OfType<ScrollBar>().Single(x => x.Orientation == orientation && x.IsVisible));
    }

    private static Thumb Handle(ScrollBar bar)
        => bar.GetVisualDescendants().OfType<Thumb>().Single();
}
