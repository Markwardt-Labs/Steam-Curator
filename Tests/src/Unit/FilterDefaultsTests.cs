namespace Markwardt.SteamCurator.Tests;

public sealed class FilterDefaultsTests
{
    private readonly TestLibrary test = new();
    private readonly LibraryViewModel library;

    public FilterDefaultsTests()
    {
        test.Add(1, "Alpha", 70, 100, 1);
        test.Add(2, "Beta", 90, 100, 1, 2);
        test.Add(3, "Gamma", 99, 5000, 3);
        test.Trait(2, GameTraits.Multiplayer);
        test.Wishlist.AddRange([1, 3]);
        library = test.Create();
    }

    [Fact]
    public async Task ListsStartFilteredByTheDefaults()
    {
        test.Defaults = new() { IncludedOwnership = GameOwnership.Owned, IncludedTags = [Tag(1, "Action")], ExcludedTraits = GameTraits.Multiplayer };

        await Open();

        Assert.Equal(["Alpha"], Names());
        Assert.Equal("1 of 3 games", library.Summary);
        Assert.Equal(3, library.ChosenFilterCount);
        Assert.False(library.ResetFiltersCommand.CanExecute(null));
        library.Show(GameOwnership.Wishlisted);
        Assert.Equal(["Alpha"], Names());
    }

    [Fact]
    public async Task AllGamesAreSearchedWithTheDefaults()
    {
        test.Defaults = new() { IncludedTags = [Tag(1, "Action")], ExcludedTags = [Tag(3, "Horror")], IncludedTraits = GameTraits.CoOp };
        test.Found(1, 2);
        await Open();

        await library.Searching;

        test.Store.Verify(x => x.Search(It.Is<StoreSearchQuery>(q => q.Term == "" && q.IncludedTags.SequenceEqual(new[] { 1 }) && q.ExcludedTags.SequenceEqual(new[] { 3 })
            && q.RequiredTraits == GameTraits.CoOp && q.Start == 0 && q.Count == 50 && q.Country == "CA"), It.IsAny<CancellationToken>()));
    }

    [Fact]
    public async Task TheDefaultsApplyBeforeTheStoreHasNamedItsTags()
    {
        test.Defaults = new() { IncludedOwnership = GameOwnership.Owned, IncludedTags = [Tag(2, "Puzzle")] };
        TaskCompletionSource<SteamSignIn> reading = test.ResumesSlowly();

        Task opening = library.Open(test.Session);

        Assert.Equal(["Puzzle"], library.Tags.Choices.Select(x => x.Name));
        Assert.Equal([2], library.Tags.Included);

        reading.SetResult(Owned());
        await opening;

        Assert.Equal(["Beta"], Names());
        Assert.Equal([2], library.Tags.Included);
        Assert.Equal(["Puzzle", "Action", "Horror"], library.Tags.Choices.Select(x => x.Name));
    }

    [Fact]
    public async Task ResettingGoesBackToTheDefaultsFromAnyChoice()
    {
        test.Defaults = new() { IncludedOwnership = GameOwnership.Owned, IncludedTags = [Tag(1, "Action")] };
        await Open();

        Choice("Action").IncludeCommand.Execute(null);
        Choice("Horror").IncludeCommand.Execute(null);
        Assert.Equal(["Gamma"], Names());
        Assert.True(library.ResetFiltersCommand.CanExecute(null));

        library.ResetFiltersCommand.Execute(null);

        Assert.Equal(["Alpha", "Beta"], Names().Order());
        Assert.False(library.ResetFiltersCommand.CanExecute(null));

        library.ClearFiltersCommand.Execute(null);
        library.Show(GameOwnership.Owned);

        Assert.Equal(3, library.Games.Count);
        Assert.True(library.ResetFiltersCommand.CanExecute(null));
        library.ResetFiltersCommand.Execute(null);
        Assert.Equal([1], library.Tags.Included);
    }

    [Fact]
    public async Task EveryKindOfFilterCanBeADefault()
    {
        FilterDefaults? saved = null;
        test.DefaultsStore.Setup(x => x.Save("user", It.IsAny<FilterDefaults>(), It.IsAny<CancellationToken>()))
            .Callback((string _, FilterDefaults defaults, CancellationToken _) => saved = defaults)
            .Returns(Task.CompletedTask);
        await Open();
        library.EditDefaultsCommand.Execute(null);
        IDefaultsEditor editor = library.DefaultsEditor!;
        editor.Appraisals.MaximumIndex = (int)Appraisal.Love;
        editor.Rating.MinimumText = "80";
        editor.Release.Shortcuts.Single(x => x.Label == "This year").ToggleCommand.Execute(null);
        editor.Price.MaximumText = "20";

        await editor.SaveCommand.ExecuteAsync(null);

        Assert.Equal(new AppraisalRange { Maximum = Appraisal.Love }, saved!.Appraisals);
        Assert.Equal(new NumberRange { Minimum = 80 }, saved.Rating);
        Assert.Equal(new ReleaseWindow { Period = ReleasePeriod.ThisYear }, saved.Release);
        Assert.Equal(new NumberRange { Maximum = 20 }, saved.Price);
        Assert.False(saved.IsEmpty);
        Assert.Equal(4, library.ChosenFilterCount);
        Assert.Equal("80", library.Rating.MinimumText);
        Assert.False(library.ResetFiltersCommand.CanExecute(null));

        library.Price.MaximumText = "30";
        Assert.True(library.ResetFiltersCommand.CanExecute(null));
        library.ClearFiltersCommand.Execute(null);
        Assert.Equal(0, library.ChosenFilterCount);
        Assert.Empty(library.Price.MaximumText);
        library.ResetFiltersCommand.Execute(null);
        Assert.Equal("20", library.Price.MaximumText);
        Assert.Equal("This year", library.Release.Summary);

        library.EditDefaultsCommand.Execute(null);
        Assert.Equal("80% and up", library.DefaultsEditor!.Rating.Summary);
        library.DefaultsEditor.ClearCommand.Execute(null);
        Assert.False(library.DefaultsEditor.Rating.IsActive);
        Assert.False(library.DefaultsEditor.Appraisals.IsActive);
        Assert.False(library.DefaultsEditor.Release.IsActive);
        Assert.False(library.DefaultsEditor.Price.IsActive);
    }

    [Fact]
    public async Task WithoutDefaultsResettingOnlyUnchooses()
    {
        test.Found(3, 1, 2, 3);
        await Open();
        Assert.False(library.ResetFiltersCommand.CanExecute(null));

        Choice("Horror").IncludeCommand.Execute(null);
        Assert.True(library.ResetFiltersCommand.CanExecute(null));
        library.ResetFiltersCommand.Execute(null);

        Assert.Equal(0, library.ChosenFilterCount);
        Assert.Equal(3, library.Games.Count);
    }

    [Fact]
    public async Task ARefreshLeavesTheFiltersAsTheyAre()
    {
        test.Defaults = new() { IncludedTags = [Tag(1, "Action")] };
        await Open();
        library.ClearFiltersCommand.Execute(null);

        await library.RefreshCommand.ExecuteAsync(null);

        Assert.Equal(0, library.ChosenFilterCount);
        test.DefaultsStore.Verify(x => x.Load("user", It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task TheEditorStartsWithTheDefaultsAndChangesNothingUntilSaved()
    {
        test.Defaults = new() { IncludedTags = [Tag(1, "Action")], ExcludedTraits = GameTraits.Adult };
        await Open();
        Choice("Action").IncludeCommand.Execute(null);

        library.EditDefaultsCommand.Execute(null);

        IDefaultsEditor editor = library.DefaultsEditor!;
        Assert.False(library.IsBrowsing);
        Assert.Equal([1], editor.Tags.Included);
        Assert.Equal(GameTraits.Adult, editor.Traits.Excluded);
        Assert.Equal(["Action", "Horror", "Puzzle"], editor.Tags.Choices.Select(x => x.Name));

        editor.ClearCommand.Execute(null);
        editor.Tags.Choices.Single(x => x.Name == "Horror").IncludeCommand.Execute(null);
        editor.CancelCommand.Execute(null);

        Assert.Null(library.DefaultsEditor);
        Assert.True(library.IsBrowsing);
        Assert.Equal(1, library.ChosenFilterCount);
        test.DefaultsStore.Verify(x => x.Save(It.IsAny<string>(), It.IsAny<FilterDefaults>(), It.IsAny<CancellationToken>()), Times.Never);
        library.EditDefaultsCommand.Execute(null);
        Assert.Equal([1], library.DefaultsEditor!.Tags.Included);
    }

    [Fact]
    public async Task SavingKeepsTheDefaultsAndFiltersTheListByThem()
    {
        FilterDefaults? saved = null;
        test.DefaultsStore.Setup(x => x.Save("user", It.IsAny<FilterDefaults>(), It.IsAny<CancellationToken>()))
            .Callback((string _, FilterDefaults defaults, CancellationToken _) => saved = defaults)
            .Returns(Task.CompletedTask);
        test.Found(3, 1, 2, 3);
        await Open();
        library.EditDefaultsCommand.Execute(null);
        IDefaultsEditor editor = library.DefaultsEditor!;
        editor.Show(GameOwnership.Owned);
        editor.Tags.Choices.Single(x => x.Name == "Action").IncludeCommand.Execute(null);
        editor.Tags.Choices.Single(x => x.Name == "Puzzle").ExcludeCommand.Execute(null);
        editor.Traits.Choices.Single(x => x.Name == "Co-op").ExcludeCommand.Execute(null);

        await editor.SaveCommand.ExecuteAsync(null);

        Assert.Equal(GameOwnership.Owned, saved!.IncludedOwnership);
        Assert.Equal([Tag(1, "Action")], saved.IncludedTags);
        Assert.Equal([Tag(2, "Puzzle")], saved.ExcludedTags);
        Assert.Equal(GameTraits.None, saved.IncludedTraits);
        Assert.Equal(GameTraits.CoOp, saved.ExcludedTraits);
        Assert.Null(library.DefaultsEditor);
        Assert.Equal(["Alpha"], Names());
        Assert.False(library.ResetFiltersCommand.CanExecute(null));
        library.ClearFiltersCommand.Execute(null);
        library.ResetFiltersCommand.Execute(null);
        Assert.Equal(["Alpha"], Names());
    }

    [Fact]
    public async Task AFailedSaveKeepsTheEditorOpenAndTheOldDefaults()
    {
        test.DefaultsStore.Setup(x => x.Save("user", It.IsAny<FilterDefaults>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new IOException("Disk full."));
        await Open();
        library.EditDefaultsCommand.Execute(null);
        IDefaultsEditor editor = library.DefaultsEditor!;
        editor.Tags.Choices.Single(x => x.Name == "Horror").IncludeCommand.Execute(null);

        await editor.SaveCommand.ExecuteAsync(null);

        Assert.Same(editor, library.DefaultsEditor);
        Assert.Equal("The default filters could not be saved. Disk full.", editor.ErrorMessage);
        Assert.Equal(0, library.ChosenFilterCount);
        Assert.False(library.ResetFiltersCommand.CanExecute(null));
    }

    [Fact]
    public async Task UnreadableDefaultsCannotBeEditedUntilARefreshReadsThem()
    {
        test.DefaultsStore.Setup(x => x.Load("user", It.IsAny<CancellationToken>())).ThrowsAsync(new InvalidDataException("Damaged."));
        test.Found(3, 1, 2, 3);
        await Open();

        Assert.Equal("Your default filters could not be read. Damaged.", library.ErrorMessage);
        Assert.False(library.EditDefaultsCommand.CanExecute(null));
        Assert.Equal(3, library.Games.Count);

        test.DefaultsStore.Setup(x => x.Load("user", It.IsAny<CancellationToken>()))
            .ReturnsAsync(new FilterDefaults { IncludedTags = [Tag(1, "Action")] });
        Choice("Horror").IncludeCommand.Execute(null);
        await library.RefreshCommand.ExecuteAsync(null);

        // What was chosen meanwhile stays, and Reset now leads to the defaults.
        Assert.True(library.EditDefaultsCommand.CanExecute(null));
        Assert.Equal([3], library.Tags.Included);
        library.ResetFiltersCommand.Execute(null);
        Assert.Equal([1], library.Tags.Included);
    }

    [Fact]
    public async Task ShowingAListLeavesTheEditorEvenWhenItIsAlreadyShown()
    {
        await Open();

        library.EditDefaultsCommand.Execute(null);
        library.ShowCommand.Execute(GameList.All);
        Assert.Null(library.DefaultsEditor);

        library.EditDefaultsCommand.Execute(null);
        library.ShowCommand.Execute(GameList.Ignored);
        Assert.Null(library.DefaultsEditor);
    }

    [Fact]
    public async Task OpeningTheEditorLeavesAnInformationScreen()
    {
        await Open();
        library.Show(GameOwnership.Owned);
        library.Games[0].OpenCommand.Execute(null);

        library.EditDefaultsCommand.Execute(null);

        Assert.Null(library.Details);
        Assert.NotNull(library.DefaultsEditor);
    }

    [Fact]
    public async Task SigningOutForgetsTheDefaultsAndLeavesTheEditor()
    {
        test.Defaults = new() { IncludedTags = [Tag(1, "Action")] };
        await Open();
        library.EditDefaultsCommand.Execute(null);

        library.Close();

        Assert.Null(library.DefaultsEditor);
        Assert.Equal(0, library.ChosenFilterCount);
        Assert.False(library.EditDefaultsCommand.CanExecute(null));
        Assert.False(library.ResetFiltersCommand.CanExecute(null));
    }

    private Task Open()
    {
        test.Resumes(Owned());
        return library.Open(test.Session);
    }

    private SteamSignIn Owned()
        => test.SignIn(
            new OwnedGame { AppId = 1, Name = "Alpha" },
            new OwnedGame { AppId = 2, Name = "Beta" },
            new OwnedGame { AppId = 3, Name = "Gamma" });

    private StoreTag Tag(int id, string name)
        => new() { Id = id, Name = name };

    private ITagChoice Choice(string name)
        => library.Tags.Choices.Single(x => x.Name == name);

    private IEnumerable<string> Names()
        => library.Games.Select(x => x.Name);
}
