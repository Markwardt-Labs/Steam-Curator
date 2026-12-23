namespace Markwardt.SteamCurator.Tests;

public sealed class DescriptorViewTests
{
    private readonly TestLibrary test = new();
    private readonly LibraryViewModel library;
    private readonly MainWindow window;

    public DescriptorViewTests()
    {
        test.Add(1, "Alpha", tags: 1);
        test.Add(2, "Beta", tags: 1);
        test.Described = new()
        {
            Tree = new DescriptorTree().Apply([Added("Ghosts"), Added("Traps")]).Tree,
            Descriptions = [new() { AppId = 1, Ratings = new Dictionary<int, DescriptorRating> { [1] = new(DescriptorLevel.Core, 1) } }]
        };
        test.Defaults = new() { IncludedOwnership = GameOwnership.Owned };
        test.Resumes(test.SignIn(new OwnedGame { AppId = 1, Name = "Alpha" }, new OwnedGame { AppId = 2, Name = "Beta" }));
        library = test.Create();
        window = new() { DataContext = new MainViewModel(test.Library.Object, Mock.Of<ISteamGuardPrompt>(), Mock.Of<ISessionStore>(), library) };
    }

    [AvaloniaFact]
    public void SuggestedChangesAreMarkedInTheTreeAndMadeOnlyOnceAccepted()
    {
        Open();
        Suggest("more traps", Added("Spike pits"), new() { Kind = TreeChangeKind.Remove, Id = 1 });

        library.ShowTasteCommand.Execute(null);
        DescriptorScreenView screen = Screen();

        Assert.False(library.IsBrowsing);
        Assert.Equal(["Ghosts", "Traps"], library.Taste!.Neutral.Select(x => x.Name));
        Assert.Equal("0", Line("Ghosts").ScoreText);
        Assert.False(screen.FindControl<Button>("UndoButton")!.IsEffectivelyVisible);
        Assert.False(screen.FindControl<Button>("CreateButton")!.IsEffectivelyVisible);
        Assert.False(screen.FindControl<Button>("RequestButton")!.IsEffectivelyEnabled);

        screen.FindControl<TextBox>("RequestBox")!.Text = "more traps";
        Dispatcher.UIThread.RunJobs();
        Click(screen.FindControl<Button>("RequestButton")!);

        Assert.Equal((1, 0, 1), (library.Taste.AddedCount, library.Taste.ChangedCount, library.Taste.RemovedCount));
        Assert.Equal((DescriptorChange.Removed, "Removed"), (Line("Ghosts").Change, Line("Ghosts").Mark));
        Assert.Equal((DescriptorChange.Added, "Added"), (Line("Spike pits").Change, Line("Spike pits").Mark));
        Assert.Equal(DescriptorChange.None, Line("Traps").Change);
        Assert.Equal(["added", "line", "line", "line", "removed"], Rows().SelectMany(x => x.Classes).Where(x => !x.StartsWith(':')).Order());
        Assert.DoesNotContain(Edits(), x => x.IsEffectivelyVisible && x.Name != "LeaveOutButton");
        Assert.False(screen.FindControl<Button>("TrendsButton")!.IsEffectivelyVisible);
        Assert.Contains("1 games", library.Taste.Consequence, StringComparison.Ordinal);
        Assert.Equal(2, test.Descriptors.Tree.Descriptors.Count);

        Click(screen.FindControl<Button>("AcceptButton")!);

        Assert.Equal(["Traps", "Spike pits"], test.Descriptors.Tree.Descriptors.Select(x => x.Name));
        Assert.False(library.Taste.HasChanges);
        Assert.Empty(library.Taste.Request);
        Assert.All(library.Taste.Lines, x => Assert.Equal(DescriptorChange.None, x.Change));
        Assert.NotNull(library.Taste.Outdated);
        Assert.True(screen.FindControl<Button>("RedescribeButton")!.IsVisible);

        Click(screen.FindControl<Button>("UndoButton")!);

        Assert.Equal(["Ghosts", "Traps"], test.Descriptors.Tree.Descriptors.Select(x => x.Name));

        Click(window.FindControl<TitleBar>("Caption")!.FindControl<Button>("BackButton")!);

        Assert.Null(library.Taste);
        Assert.True(library.IsBrowsing);
        window.Close();
    }

    [AvaloniaFact]
    public void ModifiedDescriptorsSayWhatWouldChangeOfThem()
    {
        Open();
        Suggest(
            string.Empty,
            new() { Kind = TreeChangeKind.Rename, Id = 1, Name = "Spirits" },
            new() { Kind = TreeChangeKind.Redefine, Id = 1, Definition = "Has spirits." },
            new() { Kind = TreeChangeKind.Merge, Id = 2, IntoId = 1 });
        library.ShowTasteCommand.Execute(null);

        Click(Screen().FindControl<Button>("TrendsButton")!);

        IDescriptorLine renamed = Line("Spirits");
        Assert.Equal((DescriptorChange.Changed, "Renamed from Ghosts, Redefined"), (renamed.Change, renamed.Mark));
        Assert.Equal(("Has spirits.", "Has Ghosts."), (renamed.Definition, renamed.OldDefinition));
        Assert.Equal((DescriptorChange.Removed, "Merged into Spirits"), (Line("Traps").Change, Line("Traps").Mark));

        Click(Screen().FindControl<Button>("DiscardButton")!);

        Assert.Equal(["Ghosts", "Traps"], library.Taste!.Lines.Select(x => x.Name));
        Assert.False(library.Taste.HasChanges);
        window.Close();
    }

    [AvaloniaFact]
    public void AResetTreeIsCreatedAnewFromTrendsAndAnythingAskedFor()
    {
        Open();
        Suggest("zombies", Added("Zombies"));
        library.ShowTasteCommand.Execute(null);
        DescriptorScreenView screen = Screen();

        Click(screen.FindControl<Button>("ResetButton")!);

        Assert.Empty(test.Descriptors.Tree.Descriptors);
        Assert.Empty(library.Taste!.Lines);
        Assert.True(screen.FindControl<TextBlock>("EmptyTreeText")!.IsVisible);
        Assert.True(screen.FindControl<Button>("CreateButton")!.IsEffectivelyVisible);
        Assert.False(screen.FindControl<Button>("TrendsButton")!.IsEffectivelyVisible);
        Assert.False(screen.FindControl<Button>("RequestButton")!.IsEffectivelyVisible);
        Assert.False(screen.FindControl<Button>("ResetButton")!.IsEffectivelyVisible);
        Assert.True(screen.FindControl<Button>("UndoButton")!.IsEffectivelyVisible);

        screen.FindControl<TextBox>("CreateRequestBox")!.Text = "zombies";
        Dispatcher.UIThread.RunJobs();
        Click(screen.FindControl<Button>("CreateButton")!);

        Assert.Equal(DescriptorChange.Added, Line("Zombies").Change);

        Click(screen.FindControl<Button>("AcceptButton")!);

        Assert.Equal(["Zombies"], test.Descriptors.Tree.Descriptors.Select(x => x.Name));

        Click(screen.FindControl<Button>("UndoButton")!);
        Click(screen.FindControl<Button>("UndoButton")!);

        Assert.Equal(["Ghosts", "Traps"], test.Descriptors.Tree.Descriptors.Select(x => x.Name));
        window.Close();
    }

    [AvaloniaFact]
    public void DescriptorsCanBeAddedEditedAndDeletedByHand()
    {
        Open();
        library.ShowTasteCommand.Execute(null);
        DescriptorScreenView screen = Screen();

        Click(screen.FindControl<Button>("AddButton")!);
        Click(In<Button>("SaveDescriptorButton"));

        Assert.Equal("Enter a name and a definition.", library.Taste!.Form!.Problem);

        In<TextBox>("NameBox").Text = "traps";
        In<TextBox>("DefinitionBox").Text = "Has snares.";
        Dispatcher.UIThread.RunJobs();
        Click(In<Button>("SaveDescriptorButton"));

        Assert.Equal("That name is taken.", library.Taste.Form!.Problem);

        In<TextBox>("NameBox").Text = "Snares";
        Dispatcher.UIThread.RunJobs();
        Click(In<Button>("SaveDescriptorButton"));

        Assert.Null(library.Taste.Form);
        Assert.Equal(["Ghosts", "Traps", "Snares"], test.Descriptors.Tree.Descriptors.Select(x => x.Name));

        Click(Edits().Single(x => x.Content is "Edit" && ((IDescriptorLine)x.DataContext!).Name == "Snares"));
        In<TextBox>("NameBox").Text = "Nets";
        In<TextBox>("DefinitionBox").Text = "Has nets.";
        Dispatcher.UIThread.RunJobs();
        Click(In<Button>("SaveDescriptorButton"));

        Descriptor nets = test.Descriptors.Tree.Find(3)!;
        Assert.Equal(("Nets", "Has nets.", 2), (nets.Name, nets.Definition, nets.Revision));

        Click(Edits().Single(x => x.Content is "Edit" && ((IDescriptorLine)x.DataContext!).Name == "Nets"));
        Click(In<Button>("DeleteDescriptorButton"));

        Assert.Equal(["Ghosts", "Traps"], test.Descriptors.Tree.Descriptors.Select(x => x.Name));
        Assert.Null(library.Taste.Form);
        window.Close();
    }

    [AvaloniaFact]
    public void TheTasteScreenSetsWhichAiAndWhetherItMayRun()
    {
        Open();
        library.ShowTasteCommand.Execute(null);
        DescriptorScreenView screen = Screen();

        screen.FindControl<ComboBox>("ProviderBox")!.SelectedItem = PromptProvider.Codex;
        Click(screen.FindControl<ToggleSwitch>("AllowToggle")!);

        Assert.Equal((PromptProvider.Codex, true), (test.Descriptors.Settings.Provider, test.Descriptors.Settings.IsAllowed));
        test.DescriptorStore.Verify(x => x.SaveSettings("user", It.Is<DescribingSettings>(s => s.IsAllowed && s.Provider == PromptProvider.Codex), It.IsAny<CancellationToken>()));
        window.Close();
    }

    [AvaloniaFact]
    public void EnterGoesOnToANewAspectAndEveryOneIsSavedAsItIsTyped()
    {
        Open();

        AppraisalView box = Appraise("Alpha");

        Assert.True(box.IsEffectivelyVisible);
        Assert.Equal("Alpha", box.FindControl<TextBlock>("GameTitle")!.Text);
        Assert.True(Assert.Single(Aspects(box, "LikedSection")).IsFocused);

        Type("The ghosts");
        Assert.Equal("The ghosts", test.Descriptors.Note(1)!.Liked);
        Press(PhysicalKey.Enter);
        Assert.Equal(2, Aspects(box, "LikedSection").Count);
        Assert.True(Aspects(box, "LikedSection")[1].IsFocused);
        Press(PhysicalKey.Enter);
        Assert.Equal(2, Aspects(box, "LikedSection").Count);
        Type("The dark");
        Aspects(box, "DislikedSection")[0].Focus();
        Type("The traps");

        Assert.Equal(("The ghosts\nThe dark", "The traps"), (test.Descriptors.Note(1)!.Liked, test.Descriptors.Note(1)!.Disliked));
        Assert.False(box.FindControl<TextBlock>("NoteFailure")!.IsVisible);

        Press(PhysicalKey.Escape);

        Assert.Null(library.Appraising);
        Assert.False(box.IsEffectivelyVisible);

        box = Appraise("Alpha");

        Assert.Equal(["The ghosts", "The dark"], Aspects(box, "LikedSection").Select(x => x.Text));
        Assert.Equal(["The traps"], Aspects(box, "DislikedSection").Select(x => x.Text));
        Assert.True(Aspects(box, "LikedSection")[1].IsFocused);
        window.Close();
    }

    [AvaloniaFact]
    public void AspectsAreEditedAndDeleted()
    {
        Open();
        AppraisalView box = Appraise("Alpha");
        Type("One");
        Press(PhysicalKey.Enter);
        Type("Two");
        Press(PhysicalKey.Enter);

        // Backspace in an empty aspect deletes it and goes back to the one before.
        Press(PhysicalKey.Backspace);

        Assert.Equal(2, Aspects(box, "LikedSection").Count);
        Assert.True(Aspects(box, "LikedSection")[1].IsFocused);
        Press(PhysicalKey.Backspace);
        Assert.Equal("One\nTw", test.Descriptors.Note(1)!.Liked);

        Click(box.FindControl<NoteSectionView>("LikedSection")!.GetVisualDescendants().OfType<Button>().First(x => x.Classes.Contains("delete")));

        Assert.Equal(["Tw"], Aspects(box, "LikedSection").Select(x => x.Text));
        Assert.Equal("Tw", test.Descriptors.Note(1)!.Liked);

        Click(box.FindControl<NoteSectionView>("LikedSection")!.FindControl<Button>("AddButton")!);
        Type("Three");

        Assert.Equal("Tw\nThree", test.Descriptors.Note(1)!.Liked);

        Click(box.FindControl<NoteSectionView>("LikedSection")!.GetVisualDescendants().OfType<Button>().First(x => x.Classes.Contains("delete")));
        Click(box.FindControl<NoteSectionView>("LikedSection")!.GetVisualDescendants().OfType<Button>().First(x => x.Classes.Contains("delete")));

        Assert.Null(test.Descriptors.Note(1));
        Assert.Empty(Assert.Single(Aspects(box, "LikedSection")).Text ?? string.Empty);
        window.Close();
    }

    [AvaloniaFact]
    public void UpAndDownGoToTheAspectAboveOrBelowAtTheEndOfItsText()
    {
        Open();
        AppraisalView box = Appraise("Alpha");
        Type("One");
        Press(PhysicalKey.Enter);
        Type("A second aspect long enough that it wraps onto more than one line of the box it is written in");
        Press(PhysicalKey.Enter);
        Type("Three");
        List<TextBox> aspects = Aspects(box, "LikedSection");

        Press(PhysicalKey.ArrowUp);

        Assert.True(aspects[1].IsFocused);
        Assert.Equal(aspects[1].Text!.Length, aspects[1].CaretIndex);

        // At once from the last of its lines, not to the line above it.
        Press(PhysicalKey.ArrowUp);
        Assert.True(aspects[0].IsFocused);
        Press(PhysicalKey.ArrowUp);
        Assert.True(aspects[0].IsFocused);
        Type("!");
        Assert.Equal("One!", aspects[0].Text);

        // The cursor goes to the end, whatever was selected there before.
        aspects[1].SelectionStart = 0;
        aspects[1].SelectionEnd = 8;
        Press(PhysicalKey.ArrowDown);
        Assert.True(aspects[1].IsFocused);
        Assert.Equal(aspects[1].Text!.Length, aspects[1].CaretIndex);
        Assert.Equal(aspects[1].SelectionStart, aspects[1].SelectionEnd);
        Press(PhysicalKey.ArrowDown);
        Press(PhysicalKey.ArrowDown);
        Assert.True(aspects[2].IsFocused);
        Type("?");
        Assert.Equal("Three?", aspects[2].Text);
        window.Close();
    }

    [AvaloniaFact]
    public void HoldingBackspaceEmptiesAnAspectAndOnlyAnotherPressDeletesIt()
    {
        Open();
        AppraisalView box = Appraise("Alpha");
        Type("One");
        Press(PhysicalKey.Enter);
        Type("Two");

        Hold(PhysicalKey.Backspace, 8);

        Assert.Equal(["One", string.Empty], Aspects(box, "LikedSection").Select(x => x.Text ?? string.Empty));
        Assert.True(Aspects(box, "LikedSection")[1].IsFocused);

        Press(PhysicalKey.Backspace);

        TextBox first = Assert.Single(Aspects(box, "LikedSection"));
        Assert.True(first.IsFocused);
        Assert.Equal("One", first.Text);
        Assert.Equal(3, first.CaretIndex);

        // Held from an empty aspect, it deletes that one and goes on into the text of the one before, no further.
        Press(PhysicalKey.Enter);
        Hold(PhysicalKey.Backspace, 8);

        Assert.Empty(Assert.Single(Aspects(box, "LikedSection")).Text ?? string.Empty);
        window.Close();
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void WhatWasTypedIsKeptHoweverTheBoxIsLeft(bool escape)
    {
        Open();
        Appraise("Alpha");
        Type("The ghosts");

        if (escape)
        {
            Press(PhysicalKey.Escape);
        }
        else
        {
            library.ShowSettingsCommand.Execute(null);
            Dispatcher.UIThread.RunJobs();
        }

        Assert.Null(library.Appraising);
        Assert.Equal("The ghosts", test.Descriptors.Note(1)!.Liked);
        window.Close();
    }

    [AvaloniaFact]
    public void TheNameStandsInForTheBannerOnlyWhereThereIsNone()
    {
        Open();

        AppraisalView box = Appraise("Alpha");

        Assert.True(box.FindControl<TextBlock>("GameTitle")!.IsEffectivelyVisible);
        window.Close();
    }

    [AvaloniaTheory]
    [InlineData(900, 299)]
    [InlineData(560, 0)]
    public void TheBoxesBannerCarriesTheTitleAtFullWidthUnlessTheWindowIsShort(int height, int expected)
    {
        test.Store.Setup(x => x.GetDetails(It.IsAny<uint>(), It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new StoreGameDetails { Game = new() { AppId = 1, Name = "Alpha" }, HeaderUrl = "header" });
        test.Images.Setup(x => x.Load("header", It.IsAny<CancellationToken>()))
            .Returns(() => Task.FromResult<Bitmap?>(new WriteableBitmap(new PixelSize(460, 215), new Vector(96, 96))));
        Open();
        window.Height = height;
        Dispatcher.UIThread.RunJobs();

        AppraisalView box = Appraise("Alpha");

        Panel banner = box.FindControl<Panel>("BannerArea")!;
        Assert.False(box.FindControl<TextBlock>("GameTitle")!.IsVisible);
        Assert.Equal(expected > 0 ? expected : box.Bounds.Height * 0.4, banner.Bounds.Height, 2d);
        window.Close();
    }

    [AvaloniaFact]
    public void TheBoxHasNoCloseButtonAndEscapeClosesItWhereverTheKeyboardIs()
    {
        Open();
        AppraisalView box = Appraise("Alpha");

        Assert.DoesNotContain(box.GetVisualDescendants().OfType<Button>(), x => x.Content is "Close");

        // Beside the lists, then with the keyboard nowhere at all.
        Click(box.FindControl<Panel>("BannerArea")!);
        Press(PhysicalKey.Escape);
        Assert.Null(library.Appraising);

        Appraise("Alpha");
        window.FocusManager!.Focus(null);
        Press(PhysicalKey.Escape);
        Assert.Null(library.Appraising);
        window.Close();
    }

    [AvaloniaFact]
    public void TheInformationScreenHasNoNotes()
    {
        Open();
        library.Games.Single(x => x.Name == "Alpha").OpenCommand.Execute(null);
        DetailsView details = Show().FindControl<DetailsView>("DetailsPage")!;

        Assert.True(details.IsEffectivelyVisible);
        Assert.DoesNotContain(details.GetVisualDescendants().OfType<TextBlock>(), x => x.Text is "WHAT YOU LIKED" or "WHAT YOU DISLIKED");
        window.Close();
    }

    [AvaloniaFact]
    public void NoNoteCanBeWrittenWhileTheNotesAreUnreadThoughTheGameCanBeAppraised()
    {
        test.DescriptorStore.Setup(x => x.Load("user", It.IsAny<CancellationToken>())).ThrowsAsync(new InvalidDataException("Damaged."));
        Open();

        AppraisalView box = Appraise("Alpha");

        Assert.False(Aspects(box, "LikedSection").Single().IsEffectivelyEnabled);
        Assert.True(box.FindControl<Button>("LoveChoice")!.IsEffectivelyEnabled);
        Assert.True(box.IsFocused);
        Press(PhysicalKey.Escape);
        Assert.Null(library.Appraising);
        window.Close();
    }

    [AvaloniaFact]
    public void TheBoxShowsTheGameAndItsAppraisalsAboveWhatWasLikedAndDisliked()
    {
        Open();

        AppraisalView box = Appraise("Alpha");

        double Top(Control control)
            => control.TranslatePoint(default, window)!.Value.Y;
        Panel banner = box.FindControl<Panel>("BannerArea")!;
        UniformGrid choices = box.FindControl<UniformGrid>("Choices")!;
        NoteSectionView liked = box.FindControl<NoteSectionView>("LikedSection")!;
        NoteSectionView disliked = box.FindControl<NoteSectionView>("DislikedSection")!;
        Assert.True(Top(banner) < Top(choices) && Top(choices) < Top(liked));
        Assert.Equal(Top(liked), Top(disliked));
        Assert.True(liked.TranslatePoint(new(liked.Bounds.Width, 0), window)!.Value.X < disliked.TranslatePoint(default, window)!.Value.X);
        Assert.Equal(["Hate", "Dislike", "Like", "Love", "Favorite"], choices.Children.OfType<Button>()
            .Select(x => x.GetVisualDescendants().OfType<TextBlock>().Single().Text));
        Assert.All(choices.Children.OfType<Button>(), x => Assert.Single(x.GetVisualDescendants().OfType<Avalonia.Controls.Shapes.Path>()));

        Button love = box.FindControl<Button>("LoveChoice")!;
        Click(love);

        Assert.Equal(Appraisal.Love, library.Games.Single(x => x.Name == "Alpha").Appraisal);
        Assert.Contains("active", love.Classes);
        Assert.NotNull(library.Appraising);

        Click(love);

        Assert.Null(library.Games.Single(x => x.Name == "Alpha").Appraisal);
        Assert.DoesNotContain("active", love.Classes);
        window.Close();
    }

    [AvaloniaFact]
    public void TheAppraisalButtonOfTheInformationScreenOpensTheSameBox()
    {
        Open();
        library.Games.Single(x => x.Name == "Alpha").OpenCommand.Execute(null);
        Button appraise = Show().FindControl<DetailsView>("DetailsPage")!.FindControl<AppraisalButton>("DetailsAppraisal")!.FindControl<Button>("Choose")!;

        Click(appraise);
        AppraisalView box = Show().FindControl<AppraisalView>("AppraisalPage")!;

        Assert.True(box.IsEffectivelyVisible);
        Click(box.FindControl<Button>("FavoriteChoice")!);
        Assert.Equal("Favorite", appraise.Content);

        Press(PhysicalKey.Escape);

        Assert.False(box.IsEffectivelyVisible);
        Assert.NotNull(library.Details);
        window.Close();
    }

    [AvaloniaFact]
    public void GamesAreFilteredByWhatTheyWereFoundToHave()
    {
        Open();
        Assert.Equal(["Alpha", "Beta"], library.Games.Select(x => x.Name).Order());

        library.Descriptors.Choices.Single(x => x.Name == "Ghosts").IncludeCommand.Execute(null);
        Dispatcher.UIThread.RunJobs();

        Assert.Equal(["Alpha"], library.Games.Select(x => x.Name));
        Assert.Equal(2, library.ChosenFilterCount);

        library.Descriptors.Choices.Single(x => x.Name == "Ghosts").ExcludeCommand.Execute(null);
        Dispatcher.UIThread.RunJobs();

        Assert.Equal(["Beta"], library.Games.Select(x => x.Name));
        window.Close();
    }

    [AvaloniaFact]
    public async Task TheTasteScreenListsTheLikedAndDislikedInColumnsByStrengthAndTheRestBelow()
    {
        NoteTheGames();
        Open();
        library.ShowTasteCommand.Execute(null);
        DescriptorScreenView screen = Screen();

        Assert.Equal(["Traps", "Ghosts"], library.Taste!.Positive.Select(x => x.Name));
        Assert.Equal(["Slugs", "Nets"], library.Taste.Negative.Select(x => x.Name));
        Assert.Equal(["Bogs", "Tedious"], library.Taste.Neutral.Select(x => x.Name));
        Assert.Equal(["+33", "+8", "−33", "−8", "0", "0"], library.Taste.Lines.Select(x => x.ScoreText));
        Assert.True(Line("Traps").Tint > Line("Ghosts").Tint && Line("Ghosts").Tint > 0);
        Assert.Equal(Line("Traps").Tint, Line("Slugs").Tint);
        Assert.Equal(0, Line("Tedious").Tint);

        Assert.True(Corner(Row("Traps")).X < Corner(Row("Slugs")).X);
        Assert.Equal(Corner(Row("Traps")).Y, Corner(Row("Slugs")).Y);
        Assert.True(Corner(Row("Ghosts")).Y > Corner(Row("Traps")).Y);
        Assert.True(Corner(Row("Bogs")).Y > Corner(Row("Ghosts")).Y + Row("Ghosts").Bounds.Height);
        Assert.Equal(["POSITIVE", "NEGATIVE", "NEUTRAL"], library.Taste.Rows.SelectMany(x => new[] { x.LeftHeading, x.RightHeading }).OfType<string>());
        Assert.Equal(["Traps", "+33", "Has Traps."], Told("Traps"));
        Assert.Equal(["Tedious", "0", "Has Tedious."], Told("Tedious"));
        Assert.Single(Tints("Traps"));
        Assert.Empty(Tints("Tedious"));

        await library.Games.Single(x => x.Name == "Alpha").AppraiseCommand.ExecuteAsync(null);
        Dispatcher.UIThread.RunJobs();

        Assert.Equal(["+17", "+8"], library.Taste.Positive.Select(x => x.ScoreText));
        window.Close();
    }

    [AvaloniaFact]
    public void OnlyTheRowsInSightAreBuiltHoweverManyDescriptorsThereAre()
    {
        test.Described = new() { Tree = new DescriptorTree().Apply(Enumerable.Range(100, 300).Select(x => Added($"Thing {x}")).ToList()).Tree };
        Open();

        library.ShowTasteCommand.Execute(null);
        DescriptorScreenView screen = Screen();

        Assert.Equal(150, library.Taste!.Rows.Count);
        Assert.InRange(Rows().Count(), 2, 60);
        window.Close();
    }

    [AvaloniaFact]
    public async Task TheDescriptorFiltersAreSplitIntoThoseLikedDislikedAndTheRestByStrength()
    {
        NoteTheGames();
        Open();

        Assert.Equal(["Traps", "Ghosts"], library.DescriptorSections.Positive.Choices.Select(x => x.Name));
        Assert.Equal(["Slugs", "Nets"], library.DescriptorSections.Negative.Choices.Select(x => x.Name));
        Assert.Equal(["Bogs", "Tedious"], library.DescriptorSections.Neutral.Choices.Select(x => x.Name));
        Assert.Equal(["Traps", "Ghosts"], library.Recommendations.Filters.DescriptorSections.Positive.Choices.Select(x => x.Name));

        await library.Games.Single(x => x.Name == "Beta").AppraiseCommand.ExecuteAsync(Appraisal.Favorite);

        Assert.Equal(["Ghosts", "Traps"], library.DescriptorSections.Positive.Choices.Select(x => x.Name));
        Assert.Equal(["Nets", "Slugs"], library.DescriptorSections.Negative.Choices.Select(x => x.Name).Order());
        window.Close();
    }

    [AvaloniaFact]
    public void AScoreCanBeSetByHandAndGivenBackToTheNotes()
    {
        NoteTheGames();
        Open();
        library.ShowTasteCommand.Execute(null);
        DescriptorScreenView screen = Screen();
        Assert.False(Mark("Traps").IsVisible);

        Edit("Traps");

        Assert.Equal((false, false, 33d), (In<CheckBox>("ScoreBox").IsChecked, In<Slider>("ScoreSlider").IsEnabled, In<Slider>("ScoreSlider").Value));
        Assert.Equal("+33", In<TextBlock>("FormScore").Text);

        In<CheckBox>("ScoreBox").IsChecked = true;
        Dispatcher.UIThread.RunJobs();

        Assert.Equal((30d, "+30"), (In<Slider>("ScoreSlider").Value, In<TextBlock>("FormScore").Text));

        In<Slider>("ScoreSlider").Focus();
        window.KeyPressQwerty(PhysicalKey.ArrowRight, RawInputModifiers.None);
        Dispatcher.UIThread.RunJobs();

        Assert.Equal((40d, "+40"), (In<Slider>("ScoreSlider").Value, In<TextBlock>("FormScore").Text));

        In<Slider>("ScoreSlider").Value = -100;
        Dispatcher.UIThread.RunJobs();

        Assert.True(In<Slider>("ScoreSlider").IsEnabled);
        Assert.Equal("−100", In<TextBlock>("FormScore").Text);

        Click(In<Button>("SaveDescriptorButton"));

        Assert.Null(library.Taste!.Form);
        Assert.Equal(-100, test.Descriptors.SetScores[2]);
        Assert.Equal(["Traps", "Slugs", "Nets"], library.Taste.Negative.Select(x => x.Name));
        Assert.True(Mark("Traps").IsVisible);
        Assert.Equal(["Traps", "−100", "Has Traps."], Told("Traps"));
        Assert.Equal("Traps", library.DescriptorSections.Negative.Choices[0].Name);
        test.DescriptorStore.Verify(x => x.SaveSetScores("user", It.IsAny<IReadOnlyDictionary<int, int>>(), It.IsAny<CancellationToken>()), Times.Once);

        Edit("Traps");
        Assert.Equal((true, -100d), (In<CheckBox>("ScoreBox").IsChecked, In<Slider>("ScoreSlider").Value));
        In<CheckBox>("ScoreBox").IsChecked = false;
        Dispatcher.UIThread.RunJobs();

        Assert.Equal((33d, "+33"), (In<Slider>("ScoreSlider").Value, In<TextBlock>("FormScore").Text));

        Click(In<Button>("SaveDescriptorButton"));

        Assert.Empty(test.Descriptors.SetScores);
        Assert.Equal(["Traps", "Ghosts"], library.Taste.Positive.Select(x => x.Name));
        Assert.False(Mark("Traps").IsVisible);
        window.Close();
    }

    [AvaloniaFact]
    public async Task ScoresSetByHandAreListedAboveTheRestOfTheirColumn()
    {
        NoteTheGames();
        Open();
        library.ShowTasteCommand.Execute(null);
        Screen();

        await test.Descriptors.SetScore(1, 17, TestContext.Current.CancellationToken);
        await test.Descriptors.SetScore(3, -17, TestContext.Current.CancellationToken);
        await test.Descriptors.SetScore(6, 0, TestContext.Current.CancellationToken);
        Dispatcher.UIThread.RunJobs();

        Assert.Equal(["Ghosts", "Traps"], library.Taste!.Positive.Select(x => x.Name));
        Assert.Equal(["Nets", "Slugs"], library.Taste.Negative.Select(x => x.Name));
        Assert.Equal(["Tedious", "Bogs"], library.Taste.Neutral.Select(x => x.Name));
        Assert.True(Corner(Row("Ghosts")).Y < Corner(Row("Traps")).Y);
        window.Close();
    }

    [AvaloniaFact]
    public void ADescriptorCanBeGivenAScoreAsItIsAdded()
    {
        Open();
        library.ShowTasteCommand.Execute(null);
        DescriptorScreenView screen = Screen();

        Click(screen.FindControl<Button>("AddButton")!);
        In<TextBox>("NameBox").Text = "Nets";
        In<TextBox>("DefinitionBox").Text = "Has nets.";
        In<CheckBox>("ScoreBox").IsChecked = true;
        In<Slider>("ScoreSlider").Value = 50;
        Dispatcher.UIThread.RunJobs();
        Click(In<Button>("SaveDescriptorButton"));

        Assert.Equal((50, true), (Line("Nets").Score, Line("Nets").IsSetByHand));
        Assert.Equal(["Nets"], library.Taste!.Positive.Select(x => x.Name));
        window.Close();
    }

    [AvaloniaFact]
    public void ALockedDescriptorSaysSoAndIsNotSuggestedForChange()
    {
        Open();
        Suggest("tidy up", new() { Kind = TreeChangeKind.Remove, Id = 1 }, new() { Kind = TreeChangeKind.Remove, Id = 2 });
        library.ShowTasteCommand.Execute(null);
        DescriptorScreenView screen = Screen();
        Assert.Equal("Lock", Line("Ghosts").LockText);

        Click(Lock("Ghosts"));

        Assert.Equal((true, "Unlock"), (Line("Ghosts").IsLocked, Line("Ghosts").LockText));
        Assert.Equal([1], test.Descriptors.Locked);
        Assert.Single(Lock("Ghosts").GetVisualDescendants().OfType<Avalonia.Controls.Shapes.Path>(), x => x.IsVisible && x.Classes.Contains("locked"));
        test.DescriptorStore.Verify(x => x.SaveLocked("user", It.Is<IReadOnlyList<int>>(ids => ids.Count == 1), It.IsAny<CancellationToken>()));

        screen.FindControl<TextBox>("RequestBox")!.Text = "tidy up";
        Dispatcher.UIThread.RunJobs();
        Click(screen.FindControl<Button>("RequestButton")!);

        Assert.Equal((DescriptorChange.None, DescriptorChange.Removed), (Line("Ghosts").Change, Line("Traps").Change));
        Assert.False(Lock("Ghosts").IsVisible);

        Click(screen.FindControl<Button>("DiscardButton")!);
        Click(Lock("Ghosts"));

        Assert.False(Line("Ghosts").IsLocked);
        Assert.Empty(test.Descriptors.Locked);
        window.Close();
    }

    [AvaloniaFact]
    public void WhatWaitsAndWhatIsBeingSuggestedIsToldInTheTopBar()
    {
        TaskCompletionSource<IReadOnlyList<TreeChange>> answer = new();
        test.Describer.Setup(x => x.Revise(It.IsAny<PromptProvider>(), It.IsAny<DescriptorTree>(), It.IsAny<TreeEvidence>(), It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .Returns(answer.Task);
        test.Described = test.Described with { Queue = [new() { AppId = 2, Priority = QueuePriority.Library, Order = 1 }] };
        Open();
        Assert.Null(library.Status);

        library.ShowTasteCommand.Execute(null);
        DescriptorScreenView screen = Screen();
        TitleBar bar = window.FindControl<TitleBar>("Caption")!;

        Assert.Equal("1 waiting", bar.FindControl<TextBlock>("StatusText")!.Text);
        Assert.False(bar.FindControl<ProgressBar>("StatusProgress")!.IsVisible);
        Assert.DoesNotContain(screen.GetVisualDescendants().OfType<ProgressBar>(), x => x.IsEffectivelyVisible);

        Click(screen.FindControl<Button>("TrendsButton")!);

        Assert.Equal("Suggesting changes...", bar.FindControl<TextBlock>("StatusText")!.Text);
        Assert.True(bar.FindControl<ProgressBar>("StatusProgress")!.IsVisible);

        answer.SetResult([]);
        Dispatcher.UIThread.RunJobs();

        Assert.Equal("1 waiting", library.Status);
        window.Close();
    }

    [AvaloniaFact]
    public void SuggestionsShowHowTheyFaredAndCanBeLeftOutOneByOne()
    {
        Open();
        Suggest(
            "tidy up",
            Added("Nets") with { Trial = new() { Fits = 2, Checked = 80, Wanted = 1, Alike = "Traps" } },
            Added("Bogs") with { Trial = new() { Fits = 0, Checked = 80 }, Broader = "Nets" },
            new() { Kind = TreeChangeKind.Remove, Id = 1 });
        library.ShowTasteCommand.Execute(null);
        DescriptorScreenView screen = Screen();
        screen.FindControl<TextBox>("RequestBox")!.Text = "tidy up";
        Dispatcher.UIThread.RunJobs();

        Click(screen.FindControl<Button>("RequestButton")!);

        Assert.Equal("Added, fits 2 of 80 games (1 wanted, 0 unwanted), same games as Traps", Line("Nets").Mark);
        Assert.Equal(("Added, fits 0 of 80 games", "Under Nets"), (Line("Bogs").Mark, Line("Bogs").Broader));
        Assert.False(Line("Traps").CanLeaveOut);

        Click(LeaveOut("Nets"));

        Assert.Equal(["Bogs", "Ghosts", "Traps"], library.Taste!.Lines.Select(x => x.Name).Order());
        Assert.Null(Line("Bogs").Broader);
        Assert.Equal((1, 1), (library.Taste.AddedCount, library.Taste.RemovedCount));

        Click(LeaveOut("Ghosts"));

        Assert.Equal((1, 0), (library.Taste.AddedCount, library.Taste.RemovedCount));

        Click(screen.FindControl<Button>("AcceptButton")!);

        Assert.Equal(["Ghosts", "Traps", "Bogs"], test.Descriptors.Tree.Descriptors.Select(x => x.Name));
        Assert.All(library.Taste.Lines, x => Assert.False(x.CanLeaveOut));
        window.Close();

        Button LeaveOut(string name)
            => Row(name).GetVisualDescendants().OfType<Button>().Single(x => x.Name == "LeaveOutButton");
    }

    [AvaloniaFact]
    public void ADescriptorIsPutUnderABroaderOneByHandAndTakenOutFromUnderIt()
    {
        Open();
        library.ShowTasteCommand.Execute(null);
        DescriptorScreenView screen = Screen();
        Edit("Traps");

        Assert.Equal(["None", "Ghosts"], library.Taste!.Form!.Broaders);
        In<ComboBox>("BroaderBox").SelectedItem = "Ghosts";
        Dispatcher.UIThread.RunJobs();
        Click(In<Button>("SaveDescriptorButton"));

        Assert.Equal(1, test.Descriptors.Tree.Find(2)!.Broader);
        Assert.Equal("Under Ghosts", Line("Traps").Broader);
        Assert.Contains("Under Ghosts", Told("Traps"));

        // Alpha has Ghosts but not Traps, and neither is under the other the wrong way round.
        Edit("Ghosts");
        Assert.Equal(["None"], library.Taste.Form!.Broaders);
        Click(In<Button>("CloseFormButton"));
        Edit("Traps");
        Assert.Equal("Ghosts", library.Taste.Form!.Broader);
        In<ComboBox>("BroaderBox").SelectedItem = "None";
        Dispatcher.UIThread.RunJobs();
        Click(In<Button>("SaveDescriptorButton"));

        Assert.Equal(0, test.Descriptors.Tree.Find(2)!.Broader);

        Click(screen.FindControl<Button>("AddButton")!);
        In<TextBox>("NameBox").Text = "Nets";
        In<TextBox>("DefinitionBox").Text = "Has nets.";
        In<ComboBox>("BroaderBox").SelectedItem = "Traps";
        Dispatcher.UIThread.RunJobs();
        Click(In<Button>("SaveDescriptorButton"));

        Assert.Equal(2, test.Descriptors.Tree.Find(3)!.Broader);
        window.Close();
    }

    [AvaloniaFact]
    public void HowFarReadingGamesForSuggestionsHasGotIsToldInTheTopBar()
    {
        TaskCompletionSource<IReadOnlyList<GameObservation>> answer = new();
        test.Describer.Setup(x => x.Observe(It.IsAny<PromptProvider>(), It.IsAny<IReadOnlyList<GameDossier>>(), It.IsAny<CancellationToken>()))
            .Returns(answer.Task);
        test.Dossiers.Setup(x => x.Read("user", It.IsAny<IReadOnlyList<uint>>(), It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((string _, IReadOnlyList<uint> ids, string _, CancellationToken _) => ids.ToDictionary(x => x, x => new GameDossier { Game = new() { AppId = x, Name = "Game" } }));
        test.Appraisals[1] = Appraisal.Love;
        Suggest(string.Empty);
        Open();
        library.ShowTasteCommand.Execute(null);
        DescriptorScreenView screen = Screen();
        TitleBar bar = window.FindControl<TitleBar>("Caption")!;

        Click(screen.FindControl<Button>("TrendsButton")!);

        Assert.Equal("Reading your games...", bar.FindControl<TextBlock>("StatusText")!.Text);
        Assert.Equal((1, 0), (library.StatusTotal, library.StatusDone));

        answer.SetResult([]);
        Dispatcher.UIThread.RunJobs();

        Assert.Equal("1 waiting", library.Status);
        Assert.Equal(0, library.StatusTotal);
        window.Close();
    }

    // Five descriptors and a judgment, of which the notes of two appraised games like two and dislike two.
    private void NoteTheGames()
    {
        test.Appraisals[1] = Appraisal.Favorite;
        test.Appraisals[2] = Appraisal.Hate;
        test.Described = new()
        {
            Tree = new DescriptorTree().Apply([Added("Ghosts"), Added("Traps"), Added("Nets"), Added("Slugs"), Added("Bogs"), Added("Tedious") with { DescriptorKind = DescriptorKind.Judgment }]).Tree,
            Notes =
            [
                new() { AppId = 1, Liked = "Traps", Disliked = "Nets", IsRead = true, Marks = [new() { DescriptorId = 2, IsLiked = true }, new() { DescriptorId = 3, IsLiked = false }] },
                new() { AppId = 2, Liked = "Ghosts", Disliked = "Slugs", IsRead = true, Marks = [new() { DescriptorId = 1, IsLiked = true }, new() { DescriptorId = 4, IsLiked = false }] }
            ]
        };
    }

    private Point Corner(Visual within)
        => within.TranslatePoint(default, window)!.Value;

    private Border Row(string name)
        => Rows().Single(x => ((IDescriptorLine)x.DataContext!).Name == name);

    private IEnumerable<string> Told(string name)
        => Row(name).GetVisualDescendants().OfType<TextBlock>().Where(x => x.IsEffectivelyVisible && !x.GetVisualAncestors().OfType<Button>().Any()).Select(x => x.Text!);

    private IEnumerable<Border> Tints(string name)
        => Row(name).GetVisualDescendants().OfType<Border>().Where(x => x.Classes.Contains("tint") && x.IsVisible);

    private Border Mark(string name)
        => Row(name).GetVisualDescendants().OfType<Border>().Single(x => x.Name == "SetByHandMark");

    private void Edit(string name)
        => Click(Edits().Single(x => x.Content is "Edit" && ((IDescriptorLine)x.DataContext!).Name == name));

    private Button Lock(string name)
        => Row(name).GetVisualDescendants().OfType<Button>().Single(x => x.Name == "LockButton");

    private void Suggest(string request, params TreeChange[] changes)
        => test.Describer.Setup(x => x.Revise(It.IsAny<PromptProvider>(), It.IsAny<DescriptorTree>(), It.IsAny<TreeEvidence>(), request, It.IsAny<CancellationToken>()))
            .ReturnsAsync(changes);

    private IDescriptorLine Line(string name)
        => library.Taste!.Lines.Single(x => x.Name == name);

    private IEnumerable<Border> Rows()
        => Screen().GetVisualDescendants().OfType<Border>().Where(x => x.Classes.Contains("line"));

    private IEnumerable<Button> Edits()
        => Screen().GetVisualDescendants().OfType<Button>().Where(x => x.DataContext is IDescriptorLine);

    private T In<T>(string name)
        where T : Control
        => Screen().GetVisualDescendants().OfType<T>().Single(x => x.Name == name);

    private TreeChange Added(string name)
        => new() { Kind = TreeChangeKind.Add, Name = name, Definition = $"Has {name}." };

    private void Open()
    {
        window.Show();
        _ = library.Open(test.Session);
        ((IMainViewModel)window.DataContext!).GetType().GetProperty(nameof(IMainViewModel.IsSignedIn))!.SetValue(window.DataContext, true);
        Dispatcher.UIThread.RunJobs();
    }

    private LibraryView Show()
    {
        Dispatcher.UIThread.RunJobs();
        return window.FindControl<LibraryView>("Lists")!;
    }

    private AppraisalView Appraise(string game)
    {
        Button poster = Show().FindControl<CardPageView>("ListPage")!.GetVisualDescendants().OfType<Button>()
            .Single(x => x.Name == "PosterButton" && x.DataContext is IGameCard card && card.Entry.Name == game);
        Point center = poster.TranslatePoint(new(poster.Bounds.Width / 2, 40), window)!.Value;
        window.MouseDown(center, MouseButton.Right);
        window.MouseUp(center, MouseButton.Right);
        Dispatcher.UIThread.RunJobs();
        MenuFlyout menu = Assert.IsType<MenuFlyout>(poster.GetVisualAncestors().OfType<Border>().First(x => x.Name == "Card").ContextFlyout);
        MenuItem item = menu.Items.OfType<MenuItem>().Single(x => x.Header is "Appraise");
        Assert.True(item.IsEffectivelyEnabled);
        item.Command!.Execute(item.CommandParameter);
        menu.Hide();
        return Show().FindControl<AppraisalView>("AppraisalPage")!;
    }

    private List<TextBox> Aspects(AppraisalView box, string section)
        => box.FindControl<NoteSectionView>(section)!.GetVisualDescendants().OfType<TextBox>().ToList();

    private void Type(string text)
    {
        window.KeyTextInput(text);
        Dispatcher.UIThread.RunJobs();
    }

    private void Press(PhysicalKey key)
    {
        window.KeyPressQwerty(key, RawInputModifiers.None);
        window.KeyReleaseQwerty(key, RawInputModifiers.None);
        Dispatcher.UIThread.RunJobs();
    }

    // A held key presses again and again before it is released.
    private void Hold(PhysicalKey key, int presses)
    {
        for (int i = 0; i < presses; i++)
        {
            window.KeyPressQwerty(key, RawInputModifiers.None);
            Dispatcher.UIThread.RunJobs();
        }

        window.KeyReleaseQwerty(key, RawInputModifiers.None);
        Dispatcher.UIThread.RunJobs();
    }

    private DescriptorScreenView Screen()
        => Show().FindControl<DescriptorScreenView>("TastePage")!;

    private void Click(Control button)
    {
        button.BringIntoView();
        Dispatcher.UIThread.RunJobs();
        Point center = button.TranslatePoint(new(button.Bounds.Width / 2, button.Bounds.Height / 2), window)!.Value;
        window.MouseDown(center, MouseButton.Left);
        window.MouseUp(center, MouseButton.Left);
        Dispatcher.UIThread.RunJobs();
    }
}
