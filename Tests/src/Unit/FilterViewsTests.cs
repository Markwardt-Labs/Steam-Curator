namespace Markwardt.SteamCurator.Tests;

public sealed class FilterViewsTests
{
    private readonly TestLibrary test = new();
    private readonly LibraryViewModel library;
    private readonly List<SavedViews> saves = [];

    public FilterViewsTests()
    {
        test.Add(1, "Alpha", 70, 100, 1);
        test.Add(2, "Beta", 90, 100, 1, 2);
        test.Add(3, "Gamma", 99, 5000, 3);
        test.Trait(2, GameTraits.Multiplayer);
        test.Wishlist.AddRange([1, 3]);
        test.ViewStore.Setup(x => x.Save("user", It.IsAny<SavedViews>(), It.IsAny<CancellationToken>()))
            .Callback((string _, SavedViews views, CancellationToken _) => saves.Add(views))
            .Returns(Task.CompletedTask);
        library = test.Create();
    }

    private IFilterViews Views => library.Views;

    [Fact]
    public async Task TheDefaultViewIsSelectedAndFiltersTheGamesFromTheStart()
    {
        test.Defaults = new() { IncludedOwnership = GameOwnership.Owned, IncludedTags = [Tag(1, "Action")], ExcludedTraits = GameTraits.Multiplayer };
        test.Views = test.Views with { Named = [View("Zebra"), View("apple")] };

        await Open();

        Assert.Equal("Default", Views.Name);
        Assert.Equal(["Default", "apple", "Zebra"], Views.Choices.Select(x => x.Name));
        Assert.Equal([true, false, false], Views.Choices.Select(x => x.IsCurrent));
        Assert.Equal(["Alpha"], Names());
        Assert.Equal(3, library.ChosenFilterCount);
        Assert.False(Views.IsChanged);
    }

    [Fact]
    public async Task TheStoreIsSearchedWithTheDefaultView()
    {
        test.Defaults = new() { IncludedTags = [Tag(1, "Action")], ExcludedTags = [Tag(3, "Horror")], IncludedTraits = GameTraits.CoOp };
        test.Found(1, 2);

        await Open();
        await library.Searching;

        test.Store.Verify(x => x.Search(It.Is<StoreSearchQuery>(q => q.Term == "" && q.IncludedTags.SequenceEqual(new[] { 1 }) && q.ExcludedTags.SequenceEqual(new[] { 3 })
            && q.RequiredTraits == GameTraits.CoOp && q.Start == 0 && q.Count == 50 && q.Country == "CA"), It.IsAny<CancellationToken>()));
    }

    [Fact]
    public async Task TheDefaultViewAppliesBeforeTheStoreHasNamedItsTags()
    {
        test.Defaults = new() { IncludedOwnership = GameOwnership.Owned, IncludedTags = [Tag(2, "Puzzle")] };
        TaskCompletionSource<SteamSignIn> reading = test.ResumesSlowly();

        Task opening = library.Open(test.Session);

        Assert.Equal(["Puzzle"], library.Tags.Choices.Select(x => x.Name));
        Assert.Equal([2], library.Tags.Included);

        reading.SetResult(Owned());
        await opening;

        Assert.Equal(["Beta"], Names());
        Assert.Equal(["Puzzle", "Action", "Horror"], library.Tags.Choices.Select(x => x.Name));
    }

    [Fact]
    public async Task ChoosingAViewFiltersByIt()
    {
        test.Defaults = Own();
        test.Views = test.Views with { Named = [View("Horror", Own() with { IncludedTags = [Tag(3, "Horror")] })] };
        await Open();

        Choose("Horror");

        Assert.Equal("Horror", Views.Name);
        Assert.Equal(["Gamma"], Names());
        Assert.False(Views.IsChanged);
        Choose("Default");
        Assert.Equal(3, library.Games.Count);
        Assert.Equal([], library.Tags.Included);
    }

    [Fact]
    public async Task ChoosingTheSelectedViewAgainBringsBackItsFilters()
    {
        test.Defaults = Own() with { IncludedTags = [Tag(1, "Action")] };
        await Open();
        Assert.False(Views.SaveCommand.CanExecute(null));

        TagChoice("Horror").IncludeCommand.Execute(null);
        Assert.True(Views.IsChanged);
        Assert.True(Views.SaveCommand.CanExecute(null));

        Choose("Default");

        Assert.Equal([1], library.Tags.Included);
        Assert.False(Views.IsChanged);
    }

    [Fact]
    public async Task ResettingBringsBackWhatTheSelectedViewHasSavedAndLeavesTheNameSearch()
    {
        test.Defaults = Own();
        test.Views = test.Views with { Named = [View("Horror", Own() with { IncludedTags = [Tag(3, "Horror")] })] };
        await Open();
        Choose("Horror");
        Assert.False(Views.RevertCommand.CanExecute(null));
        library.NameFilter = "a";
        TagChoice("Horror").ExcludeCommand.Execute(null);
        library.Sort.Choices.Single(x => x.Label == "Alphabetical").ToggleCommand.Execute(null);
        Assert.True(Views.RevertCommand.CanExecute(null));

        Views.RevertCommand.Execute(null);

        Assert.Equal("Horror", Views.Name);
        Assert.Equal([3], library.Tags.Included);
        Assert.Empty(library.Tags.Excluded);
        Assert.Equal(GameSort.Default, library.Sort.Value);
        Assert.Equal("a", library.NameFilter);
        Assert.Equal(["Gamma"], Names());
        Assert.False(Views.IsChanged);
        Assert.False(Views.RevertCommand.CanExecute(null));
        Assert.Null(Views.Prompt);
        Assert.Empty(saves);
    }

    [Fact]
    public async Task NothingCanBeResetUntilTheViewsHaveBeenRead()
    {
        test.ViewStore.Setup(x => x.Load("user", It.IsAny<CancellationToken>())).ThrowsAsync(new InvalidDataException("Damaged."));
        await Open();

        TagChoice("Action").IncludeCommand.Execute(null);

        Assert.False(Views.RevertCommand.CanExecute(null));
    }

    [Fact]
    public async Task ASearchedNameIsNoPartOfAView()
    {
        test.Defaults = Own();
        await Open();

        library.NameFilter = "Alp";
        Assert.False(Views.IsChanged);

        Choose("Default");
        Assert.Equal("Alp", library.NameFilter);
    }

    [Fact]
    public async Task SavingTheFiltersAsANewViewAsksForItsNameAndSelectsIt()
    {
        await Open();
        library.Show(GameOwnership.Owned);
        TagChoice("Action").IncludeCommand.Execute(null);

        Views.SaveAsCommand.Execute(null);
        IViewPrompt prompt = Views.Prompt!;
        Assert.True(prompt.IsNameAsked);
        Assert.Empty(prompt.Name);
        prompt.Name = "  Mine  ";
        Assert.Empty(saves);

        await prompt.ConfirmCommand.ExecuteAsync(null);

        Assert.Null(Views.Prompt);
        Assert.Equal("Mine", Views.Name);
        Assert.Equal(["Default", "Mine"], Views.Choices.Select(x => x.Name));
        Assert.False(Views.IsChanged);
        SavedView saved = Assert.Single(Assert.Single(saves).Named);
        Assert.Equal("Mine", saved.Name);
        Assert.Equal(GameOwnership.Owned, saved.Filters.IncludedOwnership);
        Assert.Equal([Tag(1, "Action")], saved.Filters.IncludedTags);
        Assert.True(saves[0].Default.IsEmpty);
        Assert.Equal(["Alpha", "Beta"], Names().Order());
    }

    [Theory]
    [InlineData("", "Type a name.")]
    [InlineData("   ", "Type a name.")]
    [InlineData("default", "There is already a view with that name.")]
    [InlineData("MINE", "There is already a view with that name.")]
    public async Task ANameThatCannotBeUsedIsRefused(string name, string refusal)
    {
        test.Views = test.Views with { Named = [View("Mine")] };
        await Open();
        Views.SaveAsCommand.Execute(null);
        IViewPrompt prompt = Views.Prompt!;
        prompt.Name = name;

        await prompt.ConfirmCommand.ExecuteAsync(null);

        Assert.Same(prompt, Views.Prompt);
        Assert.Equal(refusal, prompt.ErrorMessage);
        Assert.Empty(saves);
    }

    [Theory]
    [InlineData("Default")]
    [InlineData("Mine")]
    public async Task SavingToTheSelectedViewHappensOnceConfirmed(string name)
    {
        test.Defaults = Own();
        test.Views = test.Views with { Named = [View("Mine", Own())] };
        await Open();
        Choose(name);
        TagChoice("Horror").IncludeCommand.Execute(null);

        Views.SaveCommand.Execute(null);
        Assert.False(Views.Prompt!.IsNameAsked);
        Assert.Contains(name, Views.Prompt.Message);
        Assert.Empty(saves);
        await Views.Prompt.ConfirmCommand.ExecuteAsync(null);

        Assert.Equal(name, Views.Name);
        Assert.False(Views.IsChanged);
        SavedViews saved = Assert.Single(saves);
        Assert.Equal(name == "Default" ? [3] : [], saved.Default.IncludedTags.Select(x => x.Id));
        Assert.Equal(name == "Mine" ? [3] : [], Assert.Single(saved.Named).Filters.IncludedTags.Select(x => x.Id));
    }

    [Fact]
    public async Task CancellingAPromptChangesNothing()
    {
        test.Views = test.Views with { Named = [View("Mine")] };
        await Open();
        Choose("Mine");

        Views.DeleteCommand.Execute(null);
        Views.Prompt!.CancelCommand.Execute(null);

        Assert.Null(Views.Prompt);
        Assert.Equal("Mine", Views.Name);
        Assert.Empty(saves);
    }

    [Fact]
    public async Task TheDefaultViewCannotBeRenamedOrDeleted()
    {
        test.Views = test.Views with { Named = [View("Mine")] };
        await Open();

        Assert.False(Views.RenameCommand.CanExecute(null));
        Assert.False(Views.DeleteCommand.CanExecute(null));
        Assert.True(Views.SaveAsCommand.CanExecute(null));

        Choose("Mine");
        Assert.True(Views.RenameCommand.CanExecute(null));
        Assert.True(Views.DeleteCommand.CanExecute(null));
    }

    [Fact]
    public async Task RenamingKeepsWhatTheViewHasAndWhatIsFilteredBy()
    {
        FilterSet filters = Own() with { IncludedTags = [Tag(1, "Action")] };
        test.Views = test.Views with { Named = [View("Mine", filters)] };
        await Open();
        Choose("Mine");
        TagChoice("Horror").IncludeCommand.Execute(null);

        Views.RenameCommand.Execute(null);
        Assert.Equal("Mine", Views.Prompt!.Name);

        // Only the casing changes, which no other view stands in the way of.
        Views.Prompt.Name = "mine";
        await Views.Prompt.ConfirmCommand.ExecuteAsync(null);

        Assert.Equal("mine", Views.Name);
        SavedView saved = Assert.Single(Assert.Single(saves).Named);
        Assert.Equal("mine", saved.Name);
        Assert.Equal(filters, saved.Filters);
        Assert.Contains(3, library.Tags.Included);
        Assert.True(Views.IsChanged);
    }

    [Fact]
    public async Task TheDefaultViewIsTheDefaultOneUntilAnotherIsMade()
    {
        test.Views = test.Views with { Named = [View("Mine")] };
        await Open();

        Assert.Equal("Default", Views.StartName);
        Assert.Equal([true, false], Views.Choices.Select(x => x.IsStart));
        Assert.False(Views.MakeDefaultCommand.CanExecute(null));

        Choose("Mine");
        Assert.True(Views.MakeDefaultCommand.CanExecute(null));
        Views.MakeDefaultCommand.Execute(null);

        Assert.Equal("Mine", Assert.Single(saves).Start);
        Assert.Equal("Mine", Views.StartName);
        Assert.Equal("Mine", Views.Name);
        Assert.Equal([false, true], Views.Choices.Select(x => x.IsStart));
        Assert.False(Views.MakeDefaultCommand.CanExecute(null));

        Choose("Default");
        Assert.True(Views.MakeDefaultCommand.CanExecute(null));
        Views.MakeDefaultCommand.Execute(null);

        Assert.Null(saves[^1].Start);
        Assert.Equal([true, false], Views.Choices.Select(x => x.IsStart));
    }

    [Fact]
    public async Task TheAppStartsOnTheDefaultViewAndItsFilters()
    {
        test.Defaults = new() { IncludedOwnership = GameOwnership.Owned };
        test.Views = test.Views with { Start = "Mine", Named = [View("Mine", Own() with { IncludedTags = [Tag(2, "Puzzle")] })] };

        await Open();

        Assert.Equal("Mine", Views.Name);
        Assert.Equal([false, true], Views.Choices.Select(x => x.IsCurrent));
        Assert.Equal(["Beta"], Names());
        Assert.False(Views.IsChanged);
    }

    [Fact]
    public async Task ADefaultViewThatIsGoneFallsBackToTheDefaultOne()
    {
        test.Views = test.Views with { Start = "Gone", Named = [View("Mine")] };

        await Open();

        Assert.Equal("Default", Views.Name);
        Assert.Equal("Default", Views.StartName);
        Assert.Equal([true, false], Views.Choices.Select(x => x.IsStart));
    }

    [Fact]
    public async Task RenamingTheDefaultViewKeepsItDefaultAndDeletingItGoesBackToTheDefaultOne()
    {
        test.Views = test.Views with { Start = "Mine", Named = [View("Mine"), View("Other")] };
        await Open();

        Views.RenameCommand.Execute(null);
        Views.Prompt!.Name = "Renamed";
        await Views.Prompt.ConfirmCommand.ExecuteAsync(null);

        Assert.Equal("Renamed", Assert.Single(saves).Start);
        Assert.Equal("Renamed", Views.StartName);

        Views.DeleteCommand.Execute(null);
        await Views.Prompt!.ConfirmCommand.ExecuteAsync(null);

        Assert.Null(saves[^1].Start);
        Assert.Equal("Default", Views.StartName);
        Assert.Equal("Default", Views.Name);
    }

    [Fact]
    public async Task DeletingAViewGoesBackToTheDefaultOne()
    {
        test.Defaults = Own();
        test.Views = test.Views with { Named = [View("Mine", Own() with { IncludedTags = [Tag(3, "Horror")] }), View("Other")] };
        await Open();
        Choose("Mine");

        Views.DeleteCommand.Execute(null);
        Assert.Contains("Mine", Views.Prompt!.Message);
        await Views.Prompt.ConfirmCommand.ExecuteAsync(null);

        Assert.Null(Views.Prompt);
        Assert.Equal("Default", Views.Name);
        Assert.Equal(["Default", "Other"], Views.Choices.Select(x => x.Name));
        Assert.Equal(["Other"], Assert.Single(saves).Named.Select(x => x.Name));
        Assert.Equal(3, library.Games.Count);
        Assert.False(Views.IsChanged);
    }

    [Fact]
    public async Task AFailedSaveKeepsThePromptOpenAndTheViewsAsTheyWere()
    {
        test.ViewStore.Setup(x => x.Save("user", It.IsAny<SavedViews>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new IOException("Disk full."));
        await Open();
        Views.SaveAsCommand.Execute(null);
        IViewPrompt prompt = Views.Prompt!;
        prompt.Name = "Mine";

        await prompt.ConfirmCommand.ExecuteAsync(null);

        Assert.Same(prompt, Views.Prompt);
        Assert.Equal("The view could not be saved. Disk full.", prompt.ErrorMessage);
        Assert.Equal("Default", Views.Name);
        Assert.Equal(["Default"], Views.Choices.Select(x => x.Name));
        Assert.True(Views.SaveAsCommand.CanExecute(null));
    }

    [Fact]
    public async Task NoOtherChangeCanBeMadeWhileOneIsBeingSaved()
    {
        TaskCompletionSource saving = new();
        test.ViewStore.Setup(x => x.Save("user", It.IsAny<SavedViews>(), It.IsAny<CancellationToken>())).Returns(saving.Task);
        test.Views = test.Views with { Named = [View("Mine")] };
        await Open();
        Views.SaveAsCommand.Execute(null);
        Views.Prompt!.Name = "New";
        Task confirming = Views.Prompt.ConfirmCommand.ExecuteAsync(null);

        Views.Dismiss();
        Choose("Mine");

        Assert.False(Views.SaveAsCommand.CanExecute(null));
        Assert.Equal("Default", Views.Name);
        saving.SetResult();
        await confirming;
        Assert.Equal("New", Views.Name);
        Assert.True(Views.SaveAsCommand.CanExecute(null));
    }

    [Fact]
    public async Task EveryKindOfFilterIsKeptByAView()
    {
        await Open();
        library.Appraisals.MaximumIndex = (int)Appraisal.Love;
        library.Rating.MinimumText = "80";
        library.Release.Shortcuts.Single(x => x.Label == "This Year").ToggleCommand.Execute(null);
        library.Price.MaximumText = "20";
        library.Discount.MinimumText = "40";
        library.Traits.Choices.Single(x => x.Name == "Cooperative").ExcludeCommand.Execute(null);
        library.Hide(GameOwnership.Backburner);
        TagChoice("Puzzle").ExcludeCommand.Execute(null);

        Views.SaveCommand.Execute(null);
        await Views.Prompt!.ConfirmCommand.ExecuteAsync(null);

        FilterSet saved = Assert.Single(saves).Default;
        Assert.Equal(new AppraisalRange { Maximum = Appraisal.Love }, saved.Appraisals);
        Assert.Equal(new NumberRange { Minimum = 80 }, saved.Rating);
        Assert.Equal(new ReleaseWindow { Period = ReleasePeriod.ThisYear }, saved.Release);
        Assert.Equal(new NumberRange { Maximum = 20 }, saved.Price);
        Assert.Equal(new NumberRange { Minimum = 40 }, saved.Discount);
        Assert.Equal(GameTraits.CoOp, saved.ExcludedTraits);
        Assert.Equal(GameOwnership.Backburner, saved.ExcludedOwnership);
        Assert.Equal([Tag(2, "Puzzle")], saved.ExcludedTags);

        library.ClearFilters();
        Choose("Default");

        Assert.Equal(8, library.ChosenFilterCount);
        Assert.Equal("80", library.Rating.MinimumText);
        Assert.Equal("20", library.Price.MaximumText);
        Assert.Equal("40", library.Discount.MinimumText);
        Assert.Equal("This Year", library.Release.Summary);
    }

    [Fact]
    public async Task TurningDetailsOffIsAChangeToTheViewThatSavingKeepsAndResettingUndoes()
    {
        test.Defaults = Own();
        await Open();
        Assert.True(library.IsDetailed);

        library.IsDetailed = false;

        Assert.True(Views.IsChanged);
        Assert.True(Views.SaveCommand.CanExecute(null));
        Assert.Equal(1, library.ChosenFilterCount);
        Views.RevertCommand.Execute(null);
        Assert.True(library.IsDetailed);
        Assert.False(Views.IsChanged);

        library.IsDetailed = false;
        Views.SaveCommand.Execute(null);
        await Views.Prompt!.ConfirmCommand.ExecuteAsync(null);

        Assert.False(Assert.Single(saves).Default.IsDetailed);
        Assert.False(Views.IsChanged);
        library.IsDetailed = true;
        Assert.True(Views.IsChanged);
        Views.RevertCommand.Execute(null);
        Assert.False(library.IsDetailed);
        Assert.True(library.Recommendations.Page.IsDetailed);
    }

    [Fact]
    public async Task EachViewTurnsTheDetailsOnOrOffAsItWasSaved()
    {
        test.Defaults = Own();
        test.Views = test.Views with { Named = [View("Posters", Own() with { IsDetailed = false })] };
        await Open();
        List<string?> changed = [];
        library.PropertyChanged += (_, args) => changed.Add(args.PropertyName);
        IGameCard first = library.Page.Cards[0];

        Choose("Posters");

        Assert.False(library.IsDetailed);
        Assert.Contains(nameof(library.IsDetailed), changed);
        Assert.All(library.Page.Cards, x => Assert.True(x.IsPoster));
        Assert.NotSame(first, library.Page.Cards[0]);
        Assert.False(Views.IsChanged);

        Choose("Default");
        Assert.True(library.IsDetailed);
        Assert.All(library.Page.Cards, x => Assert.False(x.IsPoster));

        Views.SaveAsCommand.Execute(null);
        Views.Prompt!.Name = "Copy";
        library.IsDetailed = false;
        await Views.Prompt!.ConfirmCommand.ExecuteAsync(null);
        Assert.False(Assert.Single(saves).Named.Single(x => x.Name == "Copy").Filters.IsDetailed);
    }

    [Fact]
    public async Task AViewThatDiffersOnlyInTheDetailsDoesNotSearchTheStoreAgain()
    {
        test.Views = test.Views with { Named = [View("Posters", new() { IsDetailed = false })] };
        test.Found(3, 1, 2, 3);
        await Open();
        await library.Searching;
        int searches = test.Store.Invocations.Count(x => x.Method.Name == nameof(ISteamStore.Search));
        uint[] shown = [.. library.Page.Cards.Select(x => x.Entry.AppId)];

        Choose("Posters");
        await library.Searching;

        Assert.False(library.IsDetailed);
        Assert.Equal(searches, test.Store.Invocations.Count(x => x.Method.Name == nameof(ISteamStore.Search)));
        Assert.Equal(shown, library.Page.Cards.Select(x => x.Entry.AppId));
    }

    [Fact]
    public async Task TheDefaultViewShowsPostersFromTheStartAndSigningOutTurnsDetailsBackOn()
    {
        test.Defaults = Own() with { IsDetailed = false };
        await Open();

        Assert.False(library.IsDetailed);
        Assert.False(Views.IsChanged);
        library.Close();
        Assert.True(library.IsDetailed);

        await Open();
        Assert.False(library.IsDetailed);
    }

    [Fact]
    public async Task UnreadableViewsCannotBeUsedUntilARefreshReadsThem()
    {
        test.ViewStore.Setup(x => x.Load("user", It.IsAny<CancellationToken>())).ThrowsAsync(new InvalidDataException("Damaged."));
        test.Found(3, 1, 2, 3);
        await Open();

        Assert.Equal("Your views could not be read. Damaged.", library.ErrorMessage);
        Assert.False(Views.IsLoaded);
        Assert.False(Views.SaveAsCommand.CanExecute(null));
        Assert.Equal(3, library.Games.Count);

        test.ViewStore.Setup(x => x.Load("user", It.IsAny<CancellationToken>()))
            .ReturnsAsync(new SavedViews { Default = new() { IncludedTags = [Tag(1, "Action")] } });
        TagChoice("Horror").IncludeCommand.Execute(null);
        await library.RefreshCommand.ExecuteAsync(null);

        // What was chosen meanwhile stays, and the view is there to be chosen.
        Assert.True(Views.IsLoaded);
        Assert.Equal([3], library.Tags.Included);
        Assert.True(Views.IsChanged);
        Choose("Default");
        Assert.Equal([1], library.Tags.Included);
    }

    [Fact]
    public async Task ARefreshLeavesTheViewAndTheFiltersAsTheyAre()
    {
        test.Views = test.Views with { Named = [View("Mine", Own())] };
        await Open();
        Choose("Mine");
        library.ClearFilters();

        await library.RefreshCommand.ExecuteAsync(null);

        Assert.Equal("Mine", Views.Name);
        Assert.Equal(0, library.ChosenFilterCount);
        test.ViewStore.Verify(x => x.Load("user", It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task AViewKeepsTheCustomTags()
    {
        test.Defaults = Own();
        test.Tag(1, "Cozy", 1);
        test.Tag(2, "Later", 2);
        await Open();
        CustomChoice("Cozy").IncludeCommand.Execute(null);
        CustomChoice("Later").ExcludeCommand.Execute(null);
        Assert.True(Views.IsChanged);

        Views.SaveCommand.Execute(null);
        await Views.Prompt!.ConfirmCommand.ExecuteAsync(null);
        library.ClearFilters();
        Choose("Default");

        Assert.Equal([1], saves[^1].Default.IncludedCustomTags);
        Assert.Equal([2], saves[^1].Default.ExcludedCustomTags);
        Assert.Equal([1], library.CustomTags.Included);
        Assert.Equal([2], library.CustomTags.Excluded);
        Assert.Equal(["Alpha"], Names());
        Assert.False(Views.IsChanged);
    }

    [Fact]
    public async Task TheDefaultViewAppliesItsCustomTagsFromTheStart()
    {
        test.Defaults = Own() with { IncludedCustomTags = [1] };
        test.Tag(1, "Cozy", 2);

        await Open();

        Assert.Equal(["Beta"], Names());
        Assert.False(Views.IsChanged);
    }

    [Fact]
    public async Task ADeletedCustomTagDropsOutOfTheViewsThatHadIt()
    {
        test.Defaults = Own() with { IncludedCustomTags = [1] };
        test.Tag(1, "Cozy", 2);
        await Open();

        library.CustomTags.Choices[0].DeleteCommand.Execute(null);
        await library.Prompt!.ConfirmCommand.ExecuteAsync(null);

        Assert.Equal(3, library.Games.Count);
        Assert.False(Views.IsChanged);
        Choose("Default");
        Assert.Equal(3, library.Games.Count);
        Assert.Equal(0, library.CustomTags.ChosenCount);
        Assert.False(Views.IsChanged);
    }

    [Fact]
    public async Task TurningDetailsOffForTheRecommendationsIsNoChangeToTheView()
    {
        test.Defaults = Own();
        await Open();

        library.ToggleRecommendationsCommand.Execute(null);
        library.IsDetailed = false;

        Assert.False(Views.IsChanged);
        library.ShowCommand.Execute(GameList.All);
        Assert.True(library.IsDetailed);
        Assert.False(Views.IsChanged);
    }

    [Fact]
    public async Task ShowingAnotherScreenWithdrawsTheQuestion()
    {
        await Open();
        Views.SaveAsCommand.Execute(null);
        library.ToggleRecommendationsCommand.Execute(null);
        Assert.Null(Views.Prompt);

        Views.SaveAsCommand.Execute(null);
        library.ShowCommand.Execute(GameList.All);
        Assert.Null(Views.Prompt);
    }

    [Fact]
    public async Task SigningOutForgetsTheViews()
    {
        test.Views = test.Views with { Named = [View("Mine", Own())] };
        await Open();
        Choose("Mine");
        Views.DeleteCommand.Execute(null);

        library.Close();

        Assert.Null(Views.Prompt);
        Assert.False(Views.IsLoaded);
        Assert.False(Views.IsChanged);
        Assert.Equal("Default", Views.Name);
        Assert.Equal(["Default"], Views.Choices.Select(x => x.Name));
        Assert.Equal(0, library.ChosenFilterCount);
        Assert.False(Views.SaveAsCommand.CanExecute(null));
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

    private FilterSet Own()
        => new() { IncludedOwnership = GameOwnership.Owned };

    private SavedView View(string name, FilterSet? filters = null)
        => new() { Name = name, Filters = filters ?? new() };

    private void Choose(string name)
        => Views.Choices.Single(x => x.Name == name).ChooseCommand.Execute(null);

    private StoreTag Tag(int id, string name)
        => new() { Id = id, Name = name };

    private ITagChoice TagChoice(string name)
        => library.Tags.Choices.Single(x => x.Name == name);

    private ITagChoice CustomChoice(string name)
        => library.CustomTags.Choices.Single(x => x.Choice.Name == name).Choice;

    private IEnumerable<string> Names()
        => library.Games.Select(x => x.Name);
}
