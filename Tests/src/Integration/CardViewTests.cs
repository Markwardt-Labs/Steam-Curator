namespace Markwardt.SteamCurator.Tests;

public sealed class CardViewTests
{
    private readonly Mock<ISteamStore> store = new();
    private readonly Mock<IImageLoader> images = new();
    private readonly Mock<ICardCache> cache = new();
    private readonly Mock<IGameActions> actions = new();
    private readonly TaskCompletionSource<IReadOnlyList<StoreGameDetails>> details = new();
    private readonly TaskCompletionSource arrival = new();
    private readonly CardPage page;
    private readonly CardPageView view;
    private readonly Window window;

    public CardViewTests()
    {
        actions.Setup(x => x.TagName(It.IsAny<int>())).Returns((int id) => $"A rather long tag name number {id}");
        store.Setup(x => x.GetCards(It.IsAny<IReadOnlyCollection<uint>>(), "US", It.IsAny<CancellationToken>()))
            .Returns(details.Task);
        images.Setup(x => x.Load(It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .Returns(() => Picture(460, 215));
        images.Setup(x => x.LoadThumbnail(It.IsAny<string>(), It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .Returns(() => Picture(240, 135));
        cache.Setup(x => x.Load(It.IsAny<IReadOnlyCollection<uint>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new Dictionary<uint, StoreGameDetails>());
        page = new(store.Object, images.Object, cache.Object, Mock.Of<IGameSizes>());
        view = new() { DataContext = page };
        window = new() { Content = view, Width = 1000, Height = 800 };
    }

    [AvaloniaFact]
    public void CardsAreAsTallWhileLoadingAsWhenFilledAndAsEachOther()
    {
        // One with as little on it as a card can have, and one with more than there is room for.
        GameEntry bare = new(1, actions.Object);
        GameEntry full = new(2, actions.Object) { Owned = new() { AppId = 2, Name = "Owned", LastPlayed = DateTimeOffset.UnixEpoch } };
        window.Show();
        page.Show([(bare, string.Empty), (full, string.Empty)], "US", true);
        Dispatcher.UIThread.RunJobs();

        double[] loading = Heights();
        Assert.Equal(loading[0], loading[1]);
        Assert.All(Named<Border>("CardPlaceholder"), x => Assert.True(x.IsEffectivelyVisible));
        Assert.All(Named<Border>("Card"), x => Assert.False(x.IsEffectivelyEnabled));
        Assert.All(Named<Border>("CardPlaceholder").Zip(Named<Border>("Card")), x => Assert.Equal(x.Second.Bounds.Size, x.First.Bounds.Size));

        details.SetResult(
        [
            new() { Game = new() { AppId = 1, Name = "Bare" } },
            new()
            {
                Game = new()
                {
                    AppId = 2,
                    Name = "A game with a name long enough that it has to wrap onto several lines of its card, and then some more",
                    TagIds = [1, 2, 3, 4, 5, 6],
                    Traits = GameTraits.SinglePlayer | GameTraits.Multiplayer | GameTraits.CoOp | GameTraits.Adult
                },
                ShortDescription = string.Join(' ', Enumerable.Repeat("A long description.", 60)),
                HeaderUrl = "header",
                ScreenshotUrls = ["a", "b", "c"]
            }
        ]);
        Dispatcher.UIThread.RunJobs();
        Assert.True(Named<Border>("CardPlaceholder")[1].IsEffectivelyVisible);
        Assert.Equal(loading, Heights());

        arrival.SetResult();
        Dispatcher.UIThread.RunJobs();

        Assert.All(Named<Border>("CardPlaceholder"), x => Assert.False(x.IsVisible));
        Assert.All(Named<Border>("Card"), x => Assert.True(x.IsEffectivelyEnabled));
        Assert.Equal(3, page.Cards[1].Screenshots.Count);
        Assert.Equal(loading, Heights());
        TextBlock description = Named<TextBlock>("CardDescription")[1];
        Assert.True(description.Bounds.Height > 0);
        Assert.True(description.Bounds.Bottom <= Named<DockPanel>("CardText")[1].Bounds.Height);
        window.Close();
    }

    [AvaloniaFact]
    public void ACardMarksItsAppraisalInItsTopRightCornerAndNothingWithoutOne()
    {
        GameEntry entry = new(1, actions.Object);
        details.SetResult([new() { Game = new() { AppId = 1, Name = "Game" }, HeaderUrl = "header" }]);
        arrival.SetResult();
        window.Show();
        page.Show([(entry, string.Empty)], "US", true);
        Dispatcher.UIThread.RunJobs();
        Assert.False(Named<Border>("Mark").Single().IsVisible);

        HashSet<string> colors = [];
        foreach (Appraisal appraisal in Enum.GetValues<Appraisal>())
        {
            entry.Appraisal = appraisal;
            Dispatcher.UIThread.RunJobs();

            Border mark = Named<Border>("Mark").Single();
            Assert.True(mark.IsEffectivelyVisible);
            Avalonia.Controls.Shapes.Path icon = Assert.Single(mark.GetVisualDescendants().OfType<Avalonia.Controls.Shapes.Path>(), x => x.IsVisible);
            Assert.Equal($"{appraisal}Icon", icon.Name);
            Assert.True(colors.Add(icon.Fill!.ToString()!));
            Assert.Equal(appraisal.ToString(), ToolTip.GetTip(mark));

            Border card = Named<Border>("Card").Single();
            Point corner = mark.TranslatePoint(new(mark.Bounds.Width, 0), card)!.Value;
            Assert.Equal(new Point(card.Bounds.Width - 6, 6), corner);
        }

        entry.Appraisal = null;
        Dispatcher.UIThread.RunJobs();
        Assert.False(Named<Border>("Mark").Single().IsVisible);
        window.Close();
    }

    [AvaloniaFact]
    public void ACardTellsTheHoursPlayedInItsTopLeftCornerOnlyWithPlaytime()
    {
        GameEntry entry = new(1, actions.Object);
        details.SetResult([new() { Game = new() { AppId = 1, Name = "Game" }, HeaderUrl = "header" }]);
        arrival.SetResult();
        window.Show();
        page.Show([(entry, string.Empty)], "US", true);
        Dispatcher.UIThread.RunJobs();
        Border mark = Named<Border>("HoursMark").Single();
        Assert.False(mark.IsVisible);

        entry.Owned = new() { AppId = 1, Name = "Game", Playtime = TimeSpan.FromHours(2058.4) };
        Dispatcher.UIThread.RunJobs();
        Assert.True(mark.IsEffectivelyVisible);
        Assert.Equal("2k HR", Named<TextBlock>("HoursMarkText").Single().Text);
        Border card = Named<Border>("Card").Single();
        Assert.Equal(new Point(6, 6), mark.TranslatePoint(default, card)!.Value);

        entry.Owned = new() { AppId = 1, Name = "Game", Playtime = TimeSpan.FromMinutes(200) };
        Dispatcher.UIThread.RunJobs();
        Assert.Equal("3 HR", Named<TextBlock>("HoursMarkText").Single().Text);

        entry.Owned = new() { AppId = 1, Name = "Game" };
        Dispatcher.UIThread.RunJobs();
        Assert.False(mark.IsVisible);
        window.Close();
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void ACardShowsThePriceOfAGameNotOwnedWithTheOldPriceAndDiscountWhenItIsOnSale(bool isDetailed)
    {
        page.IsDetailed = isDetailed;
        GameEntry sale = new(1, actions.Object) { Info = new() { AppId = 1, Name = "Sale", PriceText = "$7.49", OriginalPriceText = "$14.99", DiscountPercent = 50 } };
        GameEntry full = new(2, actions.Object) { Info = new() { AppId = 2, Name = "Full", PriceText = "$14.99" } };
        GameEntry unpriced = new(3, actions.Object) { Info = new() { AppId = 3, Name = "Unpriced" } };
        GameEntry owned = new(4, actions.Object) { Owned = new() { AppId = 4, Name = "Owned" }, Info = new() { AppId = 4, Name = "Owned", PriceText = "$9.99" } };
        details.SetResult([]);
        arrival.SetResult();
        window.Show();
        page.Show([(sale, string.Empty), (full, string.Empty), (unpriced, string.Empty), (owned, string.Empty)], "US", true);
        Dispatcher.UIThread.RunJobs();

        Assert.Equal(["$7.49", "$14.99"], Visible<TextBlock>("PriceMarkText").Select(x => x.Text));
        Assert.Equal(["$14.99"], Visible<TextBlock>("PriceMarkOriginal").Select(x => x.Text));
        Assert.Equal(["-50%"], Visible<Border>("PriceMarkDiscount").Select(x => ((TextBlock)x.Child!).Text));

        owned.Owned = null;
        owned.Info = owned.Info! with { PriceText = "$9.99" };
        Dispatcher.UIThread.RunJobs();
        Assert.Equal(["$7.49", "$14.99", "$9.99"], Visible<TextBlock>("PriceMarkText").Select(x => x.Text));
        window.Close();
    }

    [AvaloniaFact]
    public void SectionsAreHeadedByTheNameAndIconOfTheirLevelWithABarAlongTheRow()
    {
        GameEntry loved = new(1, actions.Object) { Appraisal = Appraisal.Favorite };
        GameEntry other = new(2, actions.Object);
        page.SectionOf = x => new() { Name = x.Appraisal?.ToString() ?? "Unappraised", Appraisal = x.Appraisal };
        details.SetResult([]);
        arrival.SetResult();
        window.Show();
        page.Show([(loved, string.Empty), (other, string.Empty)], "US", true);
        Dispatcher.UIThread.RunJobs();

        Assert.Equal(["Favorite", "Unappraised"], Visible<TextBlock>("SectionName").Select(x => x.Text));
        Assert.Single(Visible<Avalonia.Controls.Shapes.Path>("SectionFavorite"));
        Assert.Empty(Visible<Avalonia.Controls.Shapes.Path>("SectionLike"));
        Assert.Single(Visible<Panel>("SectionIcon"));
        Assert.Equal(2, Visible<Border>("SectionBar").Count);
        CardGrid grid = view.GetVisualDescendants().OfType<CardGrid>().Single();
        Assert.Equal(40, Named<Border>("Card")[0].TranslatePoint(default, grid)!.Value.Y, 1.0);
        Assert.Equal(0, Visible<Border>("SectionBar")[0].TranslatePoint(default, grid)!.Value.Y, 14.0);
        window.Close();
    }

    [AvaloniaFact]
    public void ACardTellsTheSizeOfAGameNextToTheHoursPlayed()
    {
        GameEntry entry = new(1, actions.Object) { Owned = new() { AppId = 1, Name = "Game", Playtime = TimeSpan.FromHours(12) } };
        details.SetResult([new() { Game = new() { AppId = 1, Name = "Game" }, HeaderUrl = "header" }]);
        arrival.SetResult();
        window.Show();
        page.Show([(entry, string.Empty)], "US", true);
        Dispatcher.UIThread.RunJobs();
        Border size = Named<Border>("SizeMarkBox").Single();
        Border hours = Named<Border>("HoursMark").Single();
        Assert.False(size.IsVisible);

        entry.Installed = new() { AppId = 1, Path = "/games/one", SizeOnDisk = 9_600_000_000 };
        Dispatcher.UIThread.RunJobs();
        Assert.True(size.IsEffectivelyVisible);
        Assert.Equal("8.9 GB", Named<TextBlock>("SizeMarkText").Single().Text);
        Assert.Equal("12 HR", Named<TextBlock>("HoursMarkText").Single().Text);
        Border card = Named<Border>("Card").Single();
        Assert.Equal(new Point(6, 6), hours.TranslatePoint(default, card)!.Value);
        Assert.True(size.TranslatePoint(default, card)!.Value.X >= hours.Bounds.Right + 6);
        Assert.Equal(hours.TranslatePoint(default, card)!.Value.Y, size.TranslatePoint(default, card)!.Value.Y);
        Assert.DoesNotContain("updating", size.Classes);

        entry.Installed = entry.Installed with { Update = InstallUpdate.Running };
        Dispatcher.UIThread.RunJobs();
        Assert.Contains("updating", size.Classes);

        entry.Installed = null;
        Dispatcher.UIThread.RunJobs();
        Assert.False(size.IsVisible);

        // Not installed, it shows the size it would take.
        entry.StoreSize = 4_000_000_000;
        Dispatcher.UIThread.RunJobs();
        Assert.True(size.IsEffectivelyVisible);
        Assert.Equal("3.7 GB", Named<TextBlock>("SizeMarkText").Single().Text);
        Assert.Equal("Not installed, 3.7 GB", ToolTip.GetTip(size));
        Assert.DoesNotContain("updating", size.Classes);

        // Installed, it shows what Steam counted on disk.
        entry.Installed = new() { AppId = 1, Path = "/games/one", SizeOnDisk = 9_600_000_000 };
        Dispatcher.UIThread.RunJobs();
        Assert.Equal("8.9 GB", Named<TextBlock>("SizeMarkText").Single().Text);
        Assert.Equal("Installed, 8.9 GB", ToolTip.GetTip(size));
        window.Close();
    }

    [AvaloniaFact]
    public void ACardOffersTheSteamActionsOnlyWhereSteamIsFound()
    {
        GameEntry entry = new(1, actions.Object) { Owned = new() { AppId = 1, Name = "Game" } };
        details.SetResult([new() { Game = new() { AppId = 1, Name = "Game" }, HeaderUrl = "header" }]);
        arrival.SetResult();
        window.Show();
        page.Show([(entry, string.Empty)], "US", true);
        Dispatcher.UIThread.RunJobs();
        Border card = Named<Border>("Card").Single();
        MenuFlyout flyout = Assert.IsType<MenuFlyout>(card.ContextFlyout);
        flyout.ShowAt(card);
        Dispatcher.UIThread.RunJobs();
        MenuItem[] Items() => [.. flyout.Items.OfType<MenuItem>().Where(x => x.IsVisible)];
        Assert.DoesNotContain(Items(), x => x.Header as string is "Install" or "Play" or "Steam");

        entry.CanUseSteam = true;
        Dispatcher.UIThread.RunJobs();
        Assert.Contains(Items(), x => x.Header as string == "Install");
        MenuItem steam = Items().Single(x => x.Header as string == "Steam");
        Assert.DoesNotContain(steam.Items.OfType<MenuItem>().Where(x => x.IsVisible), x => x.Header as string is "Uninstall" or "Verify Files");

        entry.Installed = new() { AppId = 1, Path = "/games/one", PrefixPath = "/prefix" };
        Dispatcher.UIThread.RunJobs();
        Assert.Contains(Items(), x => x.Header as string == "Play");
        string[] shown = [.. steam.Items.OfType<MenuItem>().Where(x => x.IsVisible).Select(x => (string)x.Header!)];
        Assert.Contains("Uninstall", shown);
        Assert.Contains("Verify Files", shown);
        Assert.Contains("Open Install Folder", shown);
        Assert.Contains("Open Proton Prefix", shown);
        flyout.Hide();
        window.Close();
    }

    [AvaloniaFact]
    public void ACardMarksAnUnreleasedGameBesideItsOtherMarks()
    {
        GameEntry entry = new(1, actions.Object) { Info = new() { AppId = 1, Name = "Game", IsComingSoon = false }, Appraisal = Appraisal.Love };
        details.SetResult([new() { Game = new() { AppId = 1, Name = "Game" }, HeaderUrl = "header" }]);
        arrival.SetResult();
        window.Show();
        page.Show([(entry, string.Empty)], "US", true);
        Dispatcher.UIThread.RunJobs();
        Border unreleased = Named<Border>("UnreleasedMark").Single();
        Border appraisal = Named<Border>("Mark").Single();
        Assert.False(unreleased.IsVisible);

        entry.Info = entry.Info with { IsComingSoon = true };
        Dispatcher.UIThread.RunJobs();
        Assert.True(unreleased.IsEffectivelyVisible);
        Assert.Equal("Not released yet", ToolTip.GetTip(unreleased));
        Assert.Equal(appraisal.Bounds.Height, unreleased.Bounds.Height);
        Assert.Equal(appraisal.TranslatePoint(default, window)!.Value.Y, unreleased.TranslatePoint(default, window)!.Value.Y);
        Assert.True(appraisal.TranslatePoint(default, window)!.Value.X > unreleased.TranslatePoint(default, window)!.Value.X);

        entry.Info = entry.Info with { IsComingSoon = false };
        Dispatcher.UIThread.RunJobs();
        Assert.False(unreleased.IsVisible);
        window.Close();
    }

    [AvaloniaFact]
    public void ACardMarksTrackingAndDismissedGamesBesideItsAppraisal()
    {
        GameEntry entry = new(1, actions.Object);
        details.SetResult([new() { Game = new() { AppId = 1, Name = "Game" }, HeaderUrl = "header" }]);
        arrival.SetResult();
        window.Show();
        page.Show([(entry, string.Empty)], "US", true);
        Dispatcher.UIThread.RunJobs();
        Assert.False(Named<Border>("PriorityMark").Single().IsVisible);
        Assert.False(Named<Border>("BackburnerMark").Single().IsVisible);
        Assert.False(Named<Border>("AvoidedMark").Single().IsVisible);

        entry.SavedTracking = Tracking.Priority;
        entry.IsIgnored = true;
        entry.Appraisal = Appraisal.Like;
        Dispatcher.UIThread.RunJobs();
        Border tracked = Named<Border>("PriorityMark").Single();
        Border appraisal = Named<Border>("Mark").Single();
        Assert.True(tracked.IsEffectivelyVisible);
        Assert.False(Named<Border>("BackburnerMark").Single().IsVisible);
        Assert.False(Named<Border>("AvoidedMark").Single().IsVisible);
        Assert.Equal("Priority", ToolTip.GetTip(tracked));
        Assert.Equal(tracked.Bounds.Height, appraisal.Bounds.Height);

        entry.SavedTracking = Tracking.Tracked;
        Dispatcher.UIThread.RunJobs();
        Assert.False(tracked.IsVisible);
        tracked = Named<Border>("TrackedMark").Single();
        Assert.True(tracked.IsEffectivelyVisible);
        Assert.Equal("Tracked", ToolTip.GetTip(tracked));

        entry.SavedTracking = Tracking.Backburner;
        Dispatcher.UIThread.RunJobs();
        Assert.False(tracked.IsVisible);
        tracked = Named<Border>("BackburnerMark").Single();
        Assert.True(tracked.IsEffectivelyVisible);
        Assert.Equal("Backburner", ToolTip.GetTip(tracked));

        entry.Appraisal = null;
        Dispatcher.UIThread.RunJobs();
        Border dismissed = Named<Border>("AvoidedMark").Single();
        Assert.True(dismissed.IsEffectivelyVisible);
        Assert.Equal("Avoided", ToolTip.GetTip(dismissed));
        Assert.False(appraisal.IsVisible);
        Point trackedAt = tracked.TranslatePoint(default, window)!.Value;
        Point dismissedAt = dismissed.TranslatePoint(default, window)!.Value;
        Assert.Equal(trackedAt.Y, dismissedAt.Y);
        Assert.True(dismissedAt.X > trackedAt.X);

        entry.SavedDismissal = Dismissal.Passed;
        Dispatcher.UIThread.RunJobs();
        Assert.False(dismissed.IsVisible);
        Border passed = Named<Border>("PassedMark").Single();
        Assert.True(passed.IsEffectivelyVisible);
        Assert.Equal("Passed", ToolTip.GetTip(passed));
        entry.SavedDismissal = null;
        Dispatcher.UIThread.RunJobs();
        Assert.False(passed.IsVisible);
        Assert.True(dismissed.IsVisible);

        entry.SavedTracking = null;
        entry.IsIgnored = false;
        Dispatcher.UIThread.RunJobs();
        Assert.False(tracked.IsVisible);
        Assert.False(dismissed.IsVisible);
        window.Close();
    }

    [AvaloniaFact]
    public void APosterCardIsOnlyItsUprightPosterWithTheAppraisalInItsCorner()
    {
        GameEntry entry = new(1, actions.Object) { Appraisal = Appraisal.Love };
        window.Show();
        page.IsDetailed = false;
        page.Show([(entry, string.Empty), (new GameEntry(2, actions.Object), string.Empty)], "US", true);
        Dispatcher.UIThread.RunJobs();
        double[] loading = Heights();

        // Alpha has pictures to be had, and the other none, so only its name can say which it is.
        details.SetResult(
        [
            new() { Game = new() { AppId = 1, Name = "Alpha" }, PosterUrl = "poster", ScreenshotUrls = ["a", "b", "c"] },
            new() { Game = new() { AppId = 2, Name = "Beta" } }
        ]);
        arrival.SetResult();
        Dispatcher.UIThread.RunJobs();

        Assert.Equal(loading, Heights());
        Border card = Named<Border>("Card")[0];
        Assert.True(card.Bounds.Width < 300);
        Assert.Equal(card.Bounds.Width * 1.5, card.Bounds.Height, 1.0);
        Assert.All(Named<DockPanel>("CardDetails"), x => Assert.False(x.IsVisible));
        Assert.Equal([false, true], Named<TextBlock>("PosterName").Select(x => x.IsEffectivelyVisible));
        Border mark = Named<Border>("Mark").First(x => x.IsEffectivelyVisible);
        Assert.Equal(new Point(card.Bounds.Width - 6, 6), mark.TranslatePoint(new(mark.Bounds.Width, 0), card)!.Value);
        Assert.Single(Named<Border>("Mark"), x => x.IsEffectivelyVisible);
        images.Verify(x => x.LoadThumbnail("poster", It.IsAny<int>(), It.IsAny<CancellationToken>()));
        images.Verify(x => x.LoadThumbnail(It.IsAny<string>(), It.IsAny<int>(), It.IsAny<CancellationToken>()), Times.Once());
        window.Close();
    }

    [AvaloniaFact]
    public void ChangedPicturesTakeThePlaceOfTheOldWithoutALoadingBlock()
    {
        GameEntry entry = new(1, actions.Object);
        cache.Setup(x => x.Load(It.IsAny<IReadOnlyCollection<uint>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new Dictionary<uint, StoreGameDetails>
            {
                [1] = new() { Game = new() { AppId = 1, Name = "Game" }, HeaderUrl = "header", ScreenshotUrls = ["a", "b", "c"] }
            });
        arrival.SetResult();
        window.Show();
        page.Show([(entry, string.Empty)], "US", true);
        Dispatcher.UIThread.RunJobs();
        IGameCard card = page.Cards[0];
        Bitmap banner = card.Banner!;
        List<Bitmap> screenshots = [.. card.Screenshots];
        Assert.Equal(3, screenshots.Count);

        details.SetResult([new() { Game = new() { AppId = 1, Name = "Game" }, ShortDescription = "Newer", HeaderUrl = "new header", ScreenshotUrls = ["d", "e"] }]);
        Dispatcher.UIThread.RunJobs();

        Assert.False(card.IsLoading);
        Assert.Equal("Newer", card.Description);
        Assert.NotSame(banner, card.Banner);
        Assert.Equal(2, card.Screenshots.Count);
        Assert.Empty(card.Screenshots.Intersect(screenshots));
        Assert.All(Named<Border>("CardPlaceholder"), x => Assert.False(x.IsVisible));
        window.Close();
    }

    private async Task<Bitmap?> Picture(int width, int height)
    {
        await arrival.Task;
        return new WriteableBitmap(new PixelSize(width, height), new Vector(96, 96));
    }

    private double[] Heights()
        => [.. Named<Border>("Card").Select(x => x.Bounds.Height)];

    private List<T> Visible<T>(string name)
        where T : Control
        => [.. Named<T>(name).Where(x => x.IsEffectivelyVisible)];

    private List<T> Named<T>(string name)
        where T : Control
        => view.GetVisualDescendants().OfType<T>().Where(x => x.Name == name).ToList();
}
