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
            Tree = new DescriptorTree().Apply([Added("Ghosts", "Creatures"), Added("Traps", "Play")]).Tree,
            Descriptions = [new() { AppId = 1, Ratings = new Dictionary<int, DescriptorRating> { [1] = new(DescriptorLevel.Core, 1) } }]
        };
        test.Defaults = new() { IncludedOwnership = GameOwnership.Owned };
        test.Resumes(test.SignIn(new OwnedGame { AppId = 1, Name = "Alpha" }, new OwnedGame { AppId = 2, Name = "Beta" }));
        library = test.Create();
        window = new() { DataContext = new MainViewModel(test.Library.Object, Mock.Of<ISteamGuardPrompt>(), Mock.Of<ISessionStore>(), library) };
    }

    [AvaloniaFact]
    public void TheTasteScreenShowsTheTreeAndMakesChangesOnlyOnceAccepted()
    {
        Open();
        test.Describer.Setup(x => x.Revise(It.IsAny<PromptProvider>(), It.IsAny<DescriptorTree>(), It.IsAny<TreeEvidence>(), "more traps", It.IsAny<CancellationToken>()))
            .ReturnsAsync([Added("Spike pits", "Play"), new() { Kind = TreeChangeKind.Remove, Id = 1 }]);

        library.ShowTasteCommand.Execute(null);
        DescriptorScreenView screen = Screen();

        Assert.False(library.IsBrowsing);
        Assert.Equal(["Creatures", "Play"], library.Taste!.Branches.Select(x => x.Category));
        Assert.Equal("1", library.Taste.Branches[0].Descriptors[0].Detail);
        Assert.Equal("Update Tree", screen.FindControl<Button>("ProposeButton")!.Content);
        Assert.False(screen.FindControl<Button>("UndoButton")!.IsVisible);

        screen.FindControl<TextBox>("RequestBox")!.Text = "more traps";
        Click(screen.FindControl<Button>("ProposeButton")!);

        Assert.Equal(["Add \"Spike pits\" under Play: Has Spike pits.", "Remove \"Ghosts\""], library.Taste.Changes);
        Assert.Contains("1 described games", library.Taste.Consequence, StringComparison.Ordinal);
        Assert.Equal(2, test.Descriptors.Tree.Descriptors.Count);

        Click(screen.FindControl<Button>("AcceptButton")!);

        Assert.Equal(["Traps", "Spike pits"], test.Descriptors.Tree.Descriptors.Select(x => x.Name));
        Assert.False(library.Taste.HasChanges);
        Assert.NotNull(library.Taste.Outdated);
        Assert.True(screen.FindControl<Button>("RedescribeButton")!.IsVisible);

        Click(screen.FindControl<Button>("UndoButton")!);

        Assert.Equal(["Ghosts", "Traps"], test.Descriptors.Tree.Descriptors.Select(x => x.Name));

        Click(screen.FindControl<Button>("TasteBackButton")!);

        Assert.Null(library.Taste);
        Assert.True(library.IsBrowsing);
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
    public void TheDetailsScreenKeepsWhatTheUserWritesOfAGame()
    {
        Open();
        library.Games.Single(x => x.Name == "Alpha").OpenCommand.Execute(null);
        DetailsView details = Show().FindControl<DetailsView>("DetailsPage")!;

        Button save = details.FindControl<Button>("SaveNotesButton")!;
        Assert.False(save.IsEffectivelyEnabled);
        details.FindControl<TextBox>("LikedBox")!.Text = "The ghosts";
        Dispatcher.UIThread.RunJobs();
        Click(save);

        Assert.Equal("The ghosts", test.Descriptors.Note(1)!.Liked);
        Assert.Equal("Saved. It is read once describing is allowed under Taste.", details.FindControl<TextBlock>("NoteStatus")!.Text);
        Assert.False(save.IsEffectivelyEnabled);

        details.FindControl<TextBox>("DislikedBox")!.Text = "The traps";
        library.CloseDetailsCommand.Execute(null);

        Assert.Equal("The traps", test.Descriptors.Note(1)!.Disliked);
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

    private TreeChange Added(string name, string category)
        => new() { Kind = TreeChangeKind.Add, Name = name, Definition = $"Has {name}.", Category = category };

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
