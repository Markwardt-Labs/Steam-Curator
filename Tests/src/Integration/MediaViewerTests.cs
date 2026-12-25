namespace Markwardt.SteamCurator.Tests;

public sealed class MediaViewerTests
{
    private readonly TestLibrary test = new();
    private readonly Mock<IVideoPlayback> playback = new();
    private readonly LibraryViewModel library;
    private readonly MainWindow window;

    public MediaViewerTests()
    {
        test.Add(1, "Alpha");
        playback.SetupAllProperties();
        test.Videos.SetupAllProperties();
        test.Videos.Object.Volume = 1;
        test.Videos.Setup(x => x.Play("video")).Returns(playback.Object);
        test.Store.Setup(x => x.GetDetails(1, "CA", It.IsAny<CancellationToken>()))
            .ReturnsAsync(new StoreGameDetails
            {
                Game = new() { AppId = 1, Name = "Alpha" },
                BannerUrl = "banner",
                DescriptionMarkup = string.Join('\n', Enumerable.Repeat("A long description.", 80)),
                Media =
                [
                    new() { ThumbnailUrl = "poster-small", ImageUrl = "poster", VideoUrl = "video", Name = "Launch" },
                    new() { ThumbnailUrl = "one-small", ImageUrl = "one" },
                    new() { ThumbnailUrl = "two-small", ImageUrl = "two" }
                ]
            });
        test.Library
            .Setup(x => x.SignIn("user", "secret", It.IsAny<IAuthenticator>(), It.IsAny<IProgress<string>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(test.Session);
        test.Resumes(test.SignIn(new OwnedGame { AppId = 1, Name = "Alpha" }));
        test.Defaults = new() { IncludedOwnership = GameOwnership.Owned };
        library = test.Create();
        MainViewModel viewModel = new(test.Library.Object, Mock.Of<ISteamGuardPrompt>(), Mock.Of<ISessionStore>(), library)
        {
            Username = "user",
            Password = "secret"
        };
        window = new() { DataContext = viewModel, Height = 1300 };
    }

    private IMediaGallery Gallery => library.Details!.Gallery!;

    [AvaloniaFact]
    public void TheArrowButtonsArrowKeysAndThumbnailsCycleThroughTheMedia()
    {
        Open();
        Assert.Equal(0, View<ScrollViewer>(Details(), "Scroller").Offset.Y);
        Assert.Equal("1 of 3  -  Launch", Caption());

        Click("NextMediaButton");
        Assert.Equal("2 of 3", Caption());

        Click("PreviousMediaButton");
        Click("PreviousMediaButton");
        Assert.Equal("3 of 3", Caption());

        Press(Key.Right, PhysicalKey.ArrowRight);
        Assert.Equal("1 of 3  -  Launch", Caption());

        Press(Key.Left, PhysicalKey.ArrowLeft);
        Assert.Equal("3 of 3", Caption());

        ListBox strip = Media<ListBox>("MediaStrip");
        Assert.Equal(2, strip.SelectedIndex);
        ClickOn(strip.ContainerFromIndex(1)!);
        Assert.Equal("2 of 3", Caption());

        // With a thumbnail focused the keys still move one at a time.
        Press(Key.Right, PhysicalKey.ArrowRight);
        Assert.Equal("3 of 3", Caption());
        Press(Key.Right, PhysicalKey.ArrowRight);
        Assert.Equal("1 of 3  -  Launch", Caption());
        window.Close();
    }

    [AvaloniaFact]
    public void TheArrowKeysAreLeftToASliderAndToOtherScreens()
    {
        Open();
        Media<Slider>("VolumeSlider").Focus();

        Press(Key.Left, PhysicalKey.ArrowLeft);

        Assert.Equal("1 of 3  -  Launch", Caption());
        Assert.True(test.Videos.Object.Volume < 1);

        IMediaGallery gallery = Gallery;
        Click("BackButton");
        Press(Key.Right, PhysicalKey.ArrowRight);

        Assert.Same(gallery.Items[0], gallery.Selected);
        window.Close();
    }

    [AvaloniaFact]
    public void AVideoPlaysInTheViewerUntilTheScreenIsLeft()
    {
        byte[] pixels = new byte[4 * 4 * 2];
        playback.SetupSequence(x => x.TakeFrame())
            .Returns(new VideoFrame { Width = 4, Height = 2, Pixels = pixels })
            .Returns(new VideoFrame { Width = 4, Height = 2, Pixels = pixels })
            .Returns(new VideoFrame { Width = 2, Height = 2, Pixels = pixels.AsMemory(0, 16) });
        Open();
        Assert.True(Media<Control>("VideoControls").IsEffectivelyVisible);
        Assert.True(Media<Control>("PlayBadge").IsEffectivelyVisible);

        Click("ScreenButton");

        test.Videos.Verify(x => x.Play("video"));
        Assert.False(Media<Control>("PlayBadge").IsEffectivelyVisible);
        Gallery.Update();
        Bitmap first = Gallery.Picture!;
        Gallery.Update();
        Assert.NotSame(first, Gallery.Picture);
        Gallery.Update();
        Dispatcher.UIThread.RunJobs();
        Assert.Equal(new PixelSize(2, 2), Gallery.Picture!.PixelSize);
        Assert.Same(Gallery.Picture, Media<Image>("MediaPicture").Source);

        Click("PlayButton");
        Assert.True(playback.Object.IsPaused);

        Click("BackButton");

        playback.Verify(x => x.Dispose(), Times.Once);
        window.Close();
    }

    [AvaloniaFact]
    public void AScreenshotHasNoVideoControlsAndAFailureIsShownOverTheViewer()
    {
        test.Videos.Setup(x => x.Play("video")).Throws(new VideoException("Install it."));
        Open();

        Click("ScreenButton");

        TextBlock message = Media<TextBlock>("MediaMessage");
        Assert.True(message.IsEffectivelyVisible);
        Assert.Equal("Install it.", message.Text);

        Click("NextMediaButton");

        Assert.False(message.IsEffectivelyVisible);
        Assert.False(Media<Control>("VideoControls").IsEffectivelyVisible);
        Assert.False(Media<Control>("ScreenButton").IsEffectivelyVisible);
        window.Close();
    }

    [AvaloniaFact]
    public void TheScreenOpensAtItsTopThoughTheThumbnailsAreBelowTheFold()
    {
        // Lower than the real window can be made, since the viewer otherwise leaves room for the thumbnails.
        window.MinHeight = 0;
        window.Height = 400;

        // Enough screenshots that the strip itself has to scroll.
        test.Store.Setup(x => x.GetDetails(1, "CA", It.IsAny<CancellationToken>()))
            .ReturnsAsync(new StoreGameDetails
            {
                Game = new() { AppId = 1, Name = "Alpha" },
                BannerUrl = "banner",
                DescriptionMarkup = string.Join('\n', Enumerable.Repeat("A long description.", 80)),
                Media = Enumerable.Range(1, 30).Select(x => new StoreMedia { ThumbnailUrl = $"{x}-small", ImageUrl = $"{x}" }).ToList()
            });

        Open();

        ScrollViewer scroller = View<ScrollViewer>(Details(), "Scroller");
        Assert.True(Media<ListBox>("MediaStrip").TranslatePoint(default, scroller)!.Value.Y + 66 > scroller.Bounds.Height);
        Assert.Equal(0, scroller.Offset.Y);

        // Choosing the last of many scrolls the strip to it, and still not the page. Nothing has been clicked yet, so
        // this is also the first key press on the screen.
        Press(Key.Left, PhysicalKey.ArrowLeft);

        Assert.Equal("30 of 30", Caption());
        ScrollViewer sideways = Media<ListBox>("MediaStrip").GetVisualDescendants().OfType<ScrollViewer>().Single();
        Assert.True(sideways.Offset.X > 0);
        Assert.Equal(0, scroller.Offset.Y);
        window.Close();
    }

    [AvaloniaTheory]
    [InlineData(1000, 560)]
    [InlineData(1200, 760)]
    [InlineData(2560, 1440)]
    public void TheScreenFillsTheWindowsWidthWithTheViewerAndThumbnailsInSight(int width, int height)
    {
        window.Width = width;
        window.Height = height;
        Open();
        DetailsView details = Details();
        StackPanel main = View<StackPanel>(details, "MainColumn");
        StackPanel side = View<StackPanel>(details, "SideColumn");

        Assert.Equal(16, main.TranslatePoint(default, details)!.Value.X, 1.0);
        Assert.Equal(details.Bounds.Width - 16, side.TranslatePoint(new(side.Bounds.Width, 0), details)!.Value.X, 1.0);
        Assert.InRange(side.Bounds.Width, 340, 520);
        Assert.True(main.Bounds.Width > side.Bounds.Width);
        Assert.Equal(main.TranslatePoint(default, details)!.Value.Y, side.TranslatePoint(default, details)!.Value.Y);

        Control viewer = Media<Border>("Viewer");
        ListBox strip = Media<ListBox>("MediaStrip");
        ScrollViewer scroller = View<ScrollViewer>(details, "Scroller");
        Assert.Equal(main.Bounds.Width, viewer.Bounds.Width, 1.0);
        Assert.True(viewer.Bounds.Height >= 240);
        Assert.True(viewer.Bounds.Height <= (viewer.Bounds.Width * 9 / 16) + 1);
        Assert.True(strip.TranslatePoint(new(0, strip.Bounds.Height), scroller)!.Value.Y <= scroller.Bounds.Height);
        window.Close();
    }

    [AvaloniaFact]
    public void TheHeaderHoldsEveryButtonInOneSizeAndRowOutsideTheScrollingPage()
    {
        Open();
        DetailsView details = Details();
        ScrollViewer scroller = View<ScrollViewer>(details, "Scroller");
        List<Button> buttons =
        [
            View<AppraisalButton>(details, "DetailsAppraisal").FindControl<Button>("Choose")!,
            View<TrackingButton>(details, "DetailsTracking").FindControl<Button>("Choose")!,
            View<Button>(details, "StorePageButton")
        ];
        buttons = [.. buttons.Where(x => x.IsEffectivelyVisible)];

        Assert.True(buttons.Count >= 3);
        Assert.Single(buttons.Select(x => x.Bounds.Height).Distinct());
        Assert.Single(buttons.Select(x => Math.Round(x.TranslatePoint(default, details)!.Value.Y)).Distinct());
        Assert.All(buttons, x => Assert.DoesNotContain(scroller, x.GetVisualAncestors()));
        window.Close();
    }

    [AvaloniaFact]
    public void TheTrackingButtonDismissesAGameAndBringsItBackAlsoWhenItIsAppraised()
    {
        Open();
        DetailsView details = Details();
        Button choose = View<TrackingButton>(details, "DetailsTracking").FindControl<Button>("Choose")!;
        Assert.Equal("Track", choose.Content);
        Assert.DoesNotContain("dismissed", choose.Classes);

        choose.Flyout!.ShowAt(choose);
        Dispatcher.UIThread.RunJobs();
        MenuFlyout menu = Assert.IsType<MenuFlyout>(choose.Flyout);
        MenuItem dismiss = menu.Items.OfType<MenuItem>().Single(x => x.Header is "Avoid");
        Assert.True(dismiss.IsVisible);
        Assert.Equal(["Prioritize", "Track", "Backburn", "Pass", "Avoid", "Expel"], menu.Items.OfType<MenuItem>().Select(x => x.Header));

        dismiss.Command!.Execute(dismiss.CommandParameter);
        Dispatcher.UIThread.RunJobs();
        test.Account.Verify(x => x.SetIgnored(test.Web, 1, true, It.IsAny<CancellationToken>()), Times.Once);
        Assert.Equal("Avoided", choose.Content);
        Assert.Contains("dismissed", choose.Classes);
        Assert.True(dismiss.Icon is TextBlock { IsVisible: true });

        dismiss.Command!.Execute(dismiss.CommandParameter);
        Dispatcher.UIThread.RunJobs();
        test.Account.Verify(x => x.SetIgnored(test.Web, 1, false, It.IsAny<CancellationToken>()), Times.Once);
        Assert.Equal("Track", choose.Content);

        library.Games[0].AppraiseCommand.Execute(Appraisal.Like);
        Dispatcher.UIThread.RunJobs();
        Assert.True(dismiss.IsVisible);
        Assert.False(dismiss.Icon is TextBlock { IsVisible: true });
        menu.Hide();
        window.Close();
    }

    private void Open()
    {
        window.Show();
        ((IMainViewModel)window.DataContext!).SignInCommand.Execute(null);
        Dispatcher.UIThread.RunJobs();
        library.Games[0].OpenCommand.Execute(null);
        Dispatcher.UIThread.RunJobs();
    }

    private DetailsView Details()
        => window.FindControl<LibraryView>("Lists")!.FindControl<DetailsView>("DetailsPage")!;

    private T View<T>(Control view, string name)
        where T : Control
        => view.FindControl<T>(name)!;

    private T Media<T>(string name)
        where T : Control
        => View<T>(View<MediaGalleryView>(Details(), "Gallery"), name);

    private string? Caption()
        => Media<TextBlock>("MediaCaption").Text;

    private void Click(string name)
    {
        Dispatcher.UIThread.RunJobs();
        ClickOn(name == "BackButton" ? window.FindControl<TitleBar>("Caption")!.FindControl<Button>(name)! : Media<Button>(name));
    }

    private void ClickOn(Control control)
    {
        Dispatcher.UIThread.RunJobs();
        Point center = control.TranslatePoint(new(control.Bounds.Width / 2, control.Bounds.Height / 2), window)!.Value;
        window.MouseDown(center, MouseButton.Left);
        window.MouseUp(center, MouseButton.Left);
        Dispatcher.UIThread.RunJobs();
    }

    private void Press(Key key, PhysicalKey physical)
    {
        window.KeyPress(key, RawInputModifiers.None, physical, null);
        window.KeyRelease(key, RawInputModifiers.None, physical, null);
        Dispatcher.UIThread.RunJobs();
    }
}
