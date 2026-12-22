namespace Markwardt.SteamCurator.Tests;

public sealed class BannerViewTests
{
    private readonly Mock<ISteamStore> store = new();
    private readonly Mock<IImageLoader> images = new();
    private readonly GameDetails details;

    public BannerViewTests()
    {
        store.Setup(x => x.GetReviews(It.IsAny<StoreReviewQuery>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new StoreReviewPage { Reviews = [] });
        store.Setup(x => x.GetDetails(620, "US", It.IsAny<CancellationToken>()))
            .ReturnsAsync(new StoreGameDetails
            {
                Game = new() { AppId = 620, Name = "Portal 2" },
                BannerUrl = "hero",
                LogoUrl = "logo",
                HeaderUrl = "header",
                HeaderLargeUrl = "large header"
            });
        details = new(Mock.Of<IGameEntry>(x => x.AppId == 620 && x.Name == "Portal 2"), store.Object, images.Object, new TagFilter(), Mock.Of<IVideoPlayer>(), "US");
    }

    [AvaloniaFact]
    public async Task TheLogoLiesOverTheLowerLeftOfTheOverviewsBannerWithoutMakingRoomForItself()
    {
        Returns("hero", 960, 310);
        Returns("logo", 640, 360);

        (Window window, DetailsView view) = await Show();

        Image banner = view.FindControl<Image>("BannerImage")!;
        Image logo = view.FindControl<Image>("LogoImage")!;
        Rect art = Area(banner, window);
        Rect lettering = Area(logo, window);
        Assert.Equal(art.Height, view.FindControl<Panel>("BannerArea")!.Bounds.Height, 1d);
        Assert.Equal(art.Width / (960d / 310), art.Height, 1d);
        Assert.True(lettering.Width > 0 && art.Contains(lettering));
        Assert.True(lettering.Center.X < art.Center.X && lettering.Center.Y > art.Center.Y);
        window.Close();
    }

    [AvaloniaFact]
    public async Task WithoutALogoTheSmallBannerThatCarriesTheTitleIsShownInstead()
    {
        Bitmap header = Returns("large header", 920, 430);

        (Window window, DetailsView view) = await Show();

        Assert.Same(header, view.FindControl<Image>("BannerImage")!.Source);
        Assert.Null(view.FindControl<Image>("LogoImage")!.Source);
        images.Verify(x => x.Load("hero", It.IsAny<CancellationToken>()), Times.Never);
        window.Close();
    }

    private Bitmap Returns(string url, int width, int height)
    {
        Bitmap picture = new WriteableBitmap(new PixelSize(width, height), new Vector(96, 96));
        images.Setup(x => x.Load(url, It.IsAny<CancellationToken>()))
            .ReturnsAsync(picture);
        return picture;
    }

    private async Task<(Window Window, DetailsView View)> Show()
    {
        DetailsView view = new() { DataContext = details };
        Window window = new() { Width = 1400, Height = 900, Content = view };
        window.Show();
        await details.Load(TestContext.Current.CancellationToken);
        Dispatcher.UIThread.RunJobs();
        window.UpdateLayout();
        return (window, view);
    }

    private Rect Area(Control control, Window window)
        => new(control.TranslatePoint(default, window)!.Value, control.Bounds.Size);
}
