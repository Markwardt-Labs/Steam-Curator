namespace Markwardt.SteamCurator.Tests;

public sealed class CenteringPanelTests
{
    [AvaloniaTheory]
    [InlineData(100, 200, 100, 400, 200)]
    [InlineData(450, 200, 100, 450, 200)]
    [InlineData(100, 200, 450, 350, 200)]
    [InlineData(450, 200, 450, 450, 100)]
    public void TheMiddleIsCenteredUntilASideReachesIt(double start, double middle, double end, double left, double width)
    {
        CenteringPanel panel = new();
        panel.Children.AddRange(new[] { start, middle, end }.Select(x => new Border { Child = new Border { Width = x } }));

        panel.Measure(new(1000, 32));
        panel.Arrange(new(0, 0, 1000, 32));

        Assert.Equal(new Rect(0, 0, start, 32), panel.Children[0].Bounds);
        Assert.Equal(new Rect(left, 0, width, 32), panel.Children[1].Bounds);
        Assert.Equal(new Rect(1000 - end, 0, end, 32), panel.Children[2].Bounds);
    }
}
