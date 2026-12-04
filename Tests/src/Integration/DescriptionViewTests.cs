namespace Markwardt.SteamCurator.Tests;

public sealed class DescriptionViewTests
{
    private readonly Mock<IImageLoader> images = new();
    private readonly Mock<IVideoPlayer> videos = new();
    private readonly Mock<IVideoPlayback> playback = new();

    public DescriptionViewTests()
    {
        playback.SetupAllProperties();
        videos.Setup(x => x.Play(It.IsAny<string>())).Returns(playback.Object);
    }

    [AvaloniaFact]
    public void ShowsHeadingsStylesListsAndPicturesAsTheStoreDoes()
    {
        string host = "https://shared.akamai.steamstatic.com/";
        string markup = "[h2]Story[/h2][p]A [b]bold[/b] [i]move[/i].[/p][list][*]One[*]Two[/list][olist][*]First[/olist]"
            + $"[img src=\"{host}wide.png\" width=\"1232\" height=\"200\"][/img][p align=\"center\"][img src=\"{host}small.png\" width=\"200\" height=\"100\"][/img][/p]";
        using Description description = Create(markup);
        Window window = Show(description, out DescriptionView view, 900);

        Assert.Equal(616, view.Bounds.Width);
        List<SelectableTextBlock> texts = view.GetVisualDescendants().OfType<SelectableTextBlock>().ToList();
        Assert.Equal(["Story", "A bold move.", "One", "Two", "First"], texts.Select(x => string.Concat(x.Inlines!.OfType<Run>().Select(run => run.Text))));
        Assert.Contains("h2", texts[0].Classes);
        Assert.Equal(15, texts[0].FontSize);
        Assert.Equal(14, texts[1].FontSize);
        List<Run> runs = texts[1].Inlines!.OfType<Run>().ToList();
        Assert.Equal(FontWeight.Bold, runs.Single(x => x.Text == "bold").FontWeight);
        Assert.Equal(FontStyle.Italic, runs.Single(x => x.Text == "move").FontStyle);
        Assert.Equal(["•", "•", "1."], view.GetVisualDescendants().OfType<TextBlock>().Where(x => x.Classes.Contains("marker")).Select(x => x.Text));
        Assert.True(texts[2].TranslatePoint(default, view)!.Value.X > texts[1].TranslatePoint(default, view)!.Value.X);

        // A picture wider than the column is narrowed to it, and holds its place before it has arrived.
        List<DescriptionPictureView> pictures = view.GetVisualDescendants().OfType<DescriptionPictureView>().ToList();
        Assert.Equal(new Size(616, 100), pictures[0].Bounds.Size);
        Assert.Equal(new Size(200, 100), pictures[1].Bounds.Size);
        Assert.Equal(208, pictures[1].TranslatePoint(default, view)!.Value.X, 1.0);
        window.Close();
    }

    [AvaloniaFact]
    public void ShowsQuotesCodeRulesTablesLinksAndSpoilers()
    {
        using Description description = Create(
            "[quote=Ann]Great[/quote][code]x = 1[/code][hr][table][tr][th]Name[/th][td]Value[/td][/tr][/table]"
            + "[url=https://example.com/]site[/url] [spoiler]the end[/spoiler] [u][strike]both[/strike][/u]");
        Window window = Show(description, out DescriptionView view, 900);

        List<Border> borders = view.GetVisualDescendants().OfType<Border>().ToList();
        Assert.Single(borders, x => x.Classes.Contains("quote"));
        Assert.Single(borders, x => x.Classes.Contains("code"));
        Assert.Equal(1, borders.Single(x => x.Classes.Contains("rule")).Bounds.Height);
        Assert.Equal(2, borders.Count(x => x.Classes.Contains("cell")));
        Assert.Single(borders, x => x.Classes.Contains("header"));
        Assert.Contains(view.GetVisualDescendants().OfType<TextBlock>(), x => x.Text == "Originally posted by Ann:");

        SelectableTextBlock last = view.GetVisualDescendants().OfType<SelectableTextBlock>().Last();
        HyperlinkButton link = Assert.IsType<HyperlinkButton>(last.Inlines!.OfType<InlineUIContainer>().Single().Child);
        Assert.Equal(new Uri("https://example.com/"), link.NavigateUri);
        Assert.True(link.IsEffectivelyVisible);
        Run spoiler = last.Inlines!.OfType<Run>().Single(x => x.Text == "the end");
        Assert.Equal(Brushes.Black, spoiler.Foreground);
        Assert.Equal(2, last.Inlines!.OfType<Run>().Single(x => x.Text == "both").TextDecorations!.Count);

        window.MouseMove(last.TranslatePoint(new(50, last.Bounds.Height / 2), window)!.Value);
        Dispatcher.UIThread.RunJobs();
        Assert.Equal(Brushes.White, spoiler.Foreground);
        window.MouseMove(new(1, 590));
        Dispatcher.UIThread.RunJobs();
        Assert.Equal(Brushes.Black, spoiler.Foreground);
        window.Close();
    }

    [AvaloniaFact]
    public void AClipPlaysOnceScrolledIntoViewAndStopsOnceScrolledAway()
    {
        string clip = "https://video.steamstatic.com/clip.mp4";
        using Description description = Create(string.Concat(Enumerable.Repeat("Line.\n", 60)) + $"[img mp4=\"{clip}\" width=\"600\" height=\"300\"][/img]");
        Window window = Show(description, out DescriptionView view, 900);
        ScrollViewer scroller = (ScrollViewer)window.Content!;
        videos.Verify(x => x.Play(It.IsAny<string>()), Times.Never);

        scroller.ScrollToEnd();
        Dispatcher.UIThread.RunJobs();

        videos.Verify(x => x.Play(clip), Times.Once);
        Assert.True(description.Pictures.Single().IsInView);

        scroller.Offset = default;
        Dispatcher.UIThread.RunJobs();

        playback.Verify(x => x.Dispose(), Times.Once);
        Assert.False(description.Pictures.Single().IsInView);

        scroller.ScrollToEnd();
        Dispatcher.UIThread.RunJobs();
        window.Content = null;
        Dispatcher.UIThread.RunJobs();

        playback.Verify(x => x.Dispose(), Times.Exactly(2));
        window.Close();
    }

    private Description Create(string markup)
        => new(new DescriptionParser().Parse(markup), images.Object, videos.Object);

    private Window Show(Description description, out DescriptionView view, double width)
    {
        view = new() { DataContext = description };
        Window window = new() { Width = width, Height = 600, Content = new ScrollViewer { Content = view } };
        window.Show();
        Dispatcher.UIThread.RunJobs();
        return window;
    }
}
