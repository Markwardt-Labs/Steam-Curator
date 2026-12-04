namespace Markwardt.SteamCurator.Tests;

public sealed class CustomTagsTests
{
    private readonly TestLibrary test = new();
    private readonly LibraryViewModel library;

    public CustomTagsTests()
    {
        test.Add(1, "Alpha", 70);
        test.Add(2, "Beta", 80);
        test.Add(3, "Gamma", 90);
        test.Defaults = new() { IncludedOwnership = GameOwnership.Owned };
        library = test.Create();
    }

    private ICustomTags Tags => library.TagEditor;

    [Fact]
    public async Task GamesCarryTheirTagsByName()
    {
        test.Tag(1, "Zed", 1);
        test.Tag(2, "apple", 1);

        await Open();

        Assert.Equal("apple, Zed", Game("Alpha").CustomTagsText);
        Assert.Empty(Game("Beta").CustomTags);
        Assert.Equal(["apple", "Zed"], library.CustomTags.Choices.Select(x => x.Choice.Name));
    }

    [Fact]
    public async Task CreatingATagAsksForItsNameAndSavesIt()
    {
        await Open();

        library.CustomTags.CreateCommand.Execute(null);
        IViewPrompt prompt = library.Prompt!;
        Assert.True(prompt.IsNameAsked);
        Assert.Empty(prompt.Name);
        prompt.Name = "  Cozy  ";
        await prompt.ConfirmCommand.ExecuteAsync(null);

        Assert.Null(library.Prompt);
        Assert.Equal("Cozy", Assert.Single(test.CustomTags.Tags).Name);
        Assert.Empty(test.CustomTags.Games);
        Assert.Equal(["Cozy"], library.CustomTags.Choices.Select(x => x.Choice.Name));
    }

    [Theory]
    [InlineData("", "Type a name.")]
    [InlineData("   ", "Type a name.")]
    [InlineData("COZY", "There is already a tag with that name.")]
    public async Task ANameThatCannotBeUsedIsRefused(string name, string refusal)
    {
        test.Tag(1, "Cozy");
        await Open();
        library.CustomTags.CreateCommand.Execute(null);
        library.Prompt!.Name = name;

        await library.Prompt.ConfirmCommand.ExecuteAsync(null);

        Assert.Equal(refusal, library.Prompt!.ErrorMessage);
        Assert.Single(test.CustomTags.Tags);
    }

    [Fact]
    public async Task CancellingAPromptChangesNothing()
    {
        test.Tag(1, "Cozy", 1);
        await Open();

        library.CustomTags.Choices[0].DeleteCommand.Execute(null);
        library.Prompt!.CancelCommand.Execute(null);

        Assert.Null(library.Prompt);
        test.CustomTagStore.Verify(x => x.Save(It.IsAny<string>(), It.IsAny<CustomTagSet>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task RenamingATagShowsOnItsGamesAndLeavesItChosen()
    {
        test.Tag(1, "Cozy", 1);
        test.Tag(2, "Later");
        await Open();
        Choice("Cozy").IncludeCommand.Execute(null);

        library.CustomTags.Choices.Single(x => x.Choice.Name == "Cozy").RenameCommand.Execute(null);
        Assert.Equal("Cozy", library.Prompt!.Name);
        library.Prompt.Name = "Snug";
        await library.Prompt.ConfirmCommand.ExecuteAsync(null);

        Assert.Equal(["Later", "Snug"], library.CustomTags.Choices.Select(x => x.Choice.Name));
        Assert.True(Choice("Snug").IsIncluded);
        Assert.Equal("Snug", library.CustomTags.Summary);
        Assert.Equal("Snug", Game("Alpha").CustomTagsText);
        Assert.Equal(1, test.CustomTags.Tags.Single(x => x.Name == "Snug").Id);
    }

    [Fact]
    public async Task OnlyTheCasingOfANameCanBeChanged()
    {
        test.Tag(1, "cozy");
        await Open();
        library.CustomTags.Choices[0].RenameCommand.Execute(null);
        library.Prompt!.Name = "Cozy";

        await library.Prompt.ConfirmCommand.ExecuteAsync(null);

        Assert.Null(library.Prompt);
        Assert.Equal("Cozy", Assert.Single(test.CustomTags.Tags).Name);
    }

    [Fact]
    public async Task DeletingATagTakesItFromItsGamesAndFromTheFilters()
    {
        test.Tag(1, "Cozy", 1, 2);
        test.Tag(2, "Later", 2);
        await Open();
        Choice("Cozy").IncludeCommand.Execute(null);
        Assert.Equal(["Alpha", "Beta"], Names().Order());

        library.CustomTags.Choices[0].DeleteCommand.Execute(null);
        Assert.False(library.Prompt!.IsNameAsked);
        Assert.Equal("Delete “Cozy”? It will be removed from 2 games.", library.Prompt.Message);
        await library.Prompt.ConfirmCommand.ExecuteAsync(null);

        Assert.Equal(["Later"], library.CustomTags.Choices.Select(x => x.Choice.Name));
        Assert.Empty(library.CustomTags.Included);
        Assert.Equal(0, library.CustomTags.ChosenCount);
        Assert.Equal(["Alpha", "Beta", "Gamma"], Names().Order());
        Assert.Empty(Game("Alpha").CustomTags);
        Assert.Equal("Later", Game("Beta").CustomTagsText);
        Assert.Equal([2u], test.CustomTags.Games.Keys);
    }

    [Fact]
    public async Task ADeletedTagsNumberIsNotGivenToTheNextOne()
    {
        test.Tag(1, "Cozy");
        await Open();
        library.CustomTags.Choices[0].DeleteCommand.Execute(null);
        await library.Prompt!.ConfirmCommand.ExecuteAsync(null);

        await Create("Later");

        Assert.Equal(2, Assert.Single(test.CustomTags.Tags).Id);
    }

    [Fact]
    public async Task AGamesMenuGivesAndTakesAwayTags()
    {
        test.Tag(1, "Cozy", 1);
        test.Tag(2, "Later");
        await Open();
        IGameEntry game = Game("Alpha");
        Assert.Equal(["Cozy", "Later", "New tag..."], game.CustomTagToggles.Select(x => x.Name));
        Assert.Equal([true, false, false], game.CustomTagToggles.Select(x => x.IsChecked));

        await Toggle(game, "Later");
        await Toggle(game, "Cozy");

        Assert.Equal("Later", game.CustomTagsText);
        Assert.Equal([false, true, false], game.CustomTagToggles.Select(x => x.IsChecked));
        Assert.Equal([2], test.CustomTags.Games[1]);

        await Toggle(game, "Later");

        Assert.Empty(game.CustomTags);
        Assert.Empty(test.CustomTags.Games);
    }

    [Fact]
    public async Task ANewTagFromAGamesMenuIsGivenToIt()
    {
        await Open();
        IGameEntry game = Game("Beta");

        await Toggle(game, "New tag...");
        library.Prompt!.Name = "Cozy";
        await library.Prompt.ConfirmCommand.ExecuteAsync(null);

        Assert.Equal("Cozy", game.CustomTagsText);
        Assert.Empty(Game("Alpha").CustomTags);
        Assert.Equal(["Cozy", "New tag..."], Game("Alpha").CustomTagToggles.Select(x => x.Name));
    }

    [Fact]
    public async Task ChangesMadeWhileOneIsBeingSavedAreAllKept()
    {
        test.Tag(1, "Cozy");
        test.Tag(2, "Later");
        TaskCompletionSource slow = new();
        List<CustomTagSet> saves = [];
        test.CustomTagStore.Setup(x => x.Save("user", It.IsAny<CustomTagSet>(), It.IsAny<CancellationToken>()))
            .Returns((string _, CustomTagSet tags, CancellationToken _) =>
            {
                saves.Add(tags);
                return slow.Task;
            });
        await Open();

        Task first = Toggle(Game("Alpha"), "Cozy");
        Task second = Toggle(Game("Alpha"), "Later");
        Assert.Empty(Game("Alpha").CustomTags);
        slow.SetResult();
        await Task.WhenAll(first, second);

        Assert.Equal("Cozy, Later", Game("Alpha").CustomTagsText);
        Assert.Equal([1, 2], saves[^1].Games[1]);
    }

    [Fact]
    public async Task AChangeThatCannotBeSavedIsNotShown()
    {
        test.Tag(1, "Cozy");
        test.CustomTagStore.Setup(x => x.Save("user", It.IsAny<CustomTagSet>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new IOException("Disk full."));
        await Open();

        await Toggle(Game("Alpha"), "Cozy");

        Assert.Equal("Alpha: the tag could not be saved. Disk full.", library.ErrorMessage);
        Assert.Empty(Game("Alpha").CustomTags);

        library.CustomTags.CreateCommand.Execute(null);
        library.Prompt!.Name = "Later";
        await library.Prompt.ConfirmCommand.ExecuteAsync(null);

        Assert.Equal("The tag could not be saved. Disk full.", library.Prompt!.ErrorMessage);
        Assert.Equal(["Cozy"], library.CustomTags.Choices.Select(x => x.Choice.Name));
    }

    [Fact]
    public async Task UnreadableTagsCannotBeChangedUntilARefreshReadsThem()
    {
        test.CustomTagStore.SetupSequence(x => x.Load("user", It.IsAny<CancellationToken>()))
            .ThrowsAsync(new InvalidDataException("Damaged."))
            .ReturnsAsync(new CustomTagSet { Tags = [new() { Id = 1, Name = "Cozy" }] });

        await Open();

        Assert.Equal("Your custom tags could not be read. Damaged.", library.ErrorMessage);
        Assert.False(library.CustomTags.CreateCommand.CanExecute(null));
        Assert.False(Game("Alpha").CanTag);
        Assert.Empty(Game("Alpha").CustomTagToggles);

        await library.RefreshCommand.ExecuteAsync(null);

        Assert.True(library.CustomTags.CreateCommand.CanExecute(null));
        Assert.True(Game("Alpha").CanTag);
        Assert.Equal(["Cozy", "New tag..."], Game("Alpha").CustomTagToggles.Select(x => x.Name));
    }

    [Fact]
    public async Task SigningOutForgetsTheTags()
    {
        test.Tag(1, "Cozy", 1);
        await Open();
        Choice("Cozy").IncludeCommand.Execute(null);
        library.CustomTags.CreateCommand.Execute(null);

        library.Close();

        Assert.Null(library.Prompt);
        Assert.False(Tags.IsLoaded);
        Assert.Empty(library.CustomTags.Choices);
        Assert.Equal(0, library.ChosenFilterCount);
        Assert.False(library.CustomTags.CreateCommand.CanExecute(null));
    }

    [Fact]
    public async Task IncludedTagsListTheGamesThatHaveThemAllWithoutSearching()
    {
        test.Defaults = new();
        test.Tag(1, "Cozy", 1, 3);
        test.Tag(2, "Later", 3);
        await Open(owned: false);
        await library.Searching;
        test.Store.Invocations.Clear();

        Choice("Cozy").IncludeCommand.Execute(null);

        Assert.Equal(["Gamma", "Alpha"], Names());
        Assert.Equal("2 games", library.Summary);
        Assert.Equal("All games", library.Title);
        Assert.Equal(1, library.ChosenFilterCount);

        Choice("Later").IncludeCommand.Execute(null);

        Assert.Equal(["Gamma"], Names());
        Assert.Equal("1 of 2 games", library.Summary);
        test.Store.Verify(x => x.Search(It.IsAny<StoreSearchQuery>(), It.IsAny<CancellationToken>()), Times.Never);

        library.ClearFiltersCommand.Execute(null);

        Assert.Equal(0, library.CustomTags.ChosenCount);
    }

    [Fact]
    public async Task ExcludedTagsHideGamesOfTheLibrary()
    {
        test.Tag(1, "Cozy", 1);
        await Open();

        Choice("Cozy").ExcludeCommand.Execute(null);

        Assert.Equal(["Beta", "Gamma"], Names().Order());
        Assert.Equal("2 of 3 games", library.Summary);
        Assert.Equal("no Cozy", library.CustomTags.Summary);
    }

    [Fact]
    public async Task ExcludedTagsHideGamesTheStoreFinds()
    {
        test.Defaults = new();
        test.Found(3, 1, 2, 3);
        test.Tag(1, "Cozy", 2);
        await Open(owned: false);
        await library.Searching;
        Assert.Equal(["Alpha", "Beta", "Gamma"], Names());

        Choice("Cozy").ExcludeCommand.Execute(null);
        await library.Searching;

        Assert.Equal(["Alpha", "Gamma"], Names());
        Assert.Equal("Up to 3 games", library.Summary);
    }

    [Fact]
    public async Task AGameStaysInAFilteredListUntilTheFiltersChange()
    {
        test.Tag(1, "Cozy", 1, 2);
        test.Tag(2, "Later");
        await Open();
        Choice("Cozy").IncludeCommand.Execute(null);

        await Toggle(Game("Alpha"), "Cozy");
        await library.RefreshCommand.ExecuteAsync(null);

        Assert.Equal(["Alpha", "Beta"], Names().Order());

        Choice("Later").ExcludeCommand.Execute(null);

        Assert.Equal(["Beta"], Names());
    }

    [Fact]
    public async Task TaggedGamesAreReadFromTheStoreAndKept()
    {
        LibrarySnapshot? saved = null;
        test.Cache.Setup(x => x.Save(It.IsAny<LibrarySnapshot>(), It.IsAny<CancellationToken>()))
            .Callback((LibrarySnapshot snapshot, CancellationToken _) => saved = snapshot)
            .Returns(Task.CompletedTask);
        test.Defaults = new();
        test.Tag(1, "Cozy", 3);

        await Open(owned: false);
        Choice("Cozy").IncludeCommand.Execute(null);

        Assert.Equal(["Gamma"], Names());
        Assert.Equal([3u], saved!.Info.Select(x => x.AppId));
    }

    private Task Open(bool owned = true)
    {
        test.Resumes(owned
            ? test.SignIn(
                new OwnedGame { AppId = 1, Name = "Alpha" },
                new OwnedGame { AppId = 2, Name = "Beta" },
                new OwnedGame { AppId = 3, Name = "Gamma" })
            : test.SignIn());
        return library.Open(test.Session);
    }

    private async Task Create(string name)
    {
        library.CustomTags.CreateCommand.Execute(null);
        library.Prompt!.Name = name;
        await library.Prompt.ConfirmCommand.ExecuteAsync(null);
    }

    private Task Toggle(IGameEntry game, string item)
        => game.CustomTagToggles.Single(x => x.Name == item).ToggleCommand.ExecuteAsync(null);

    private ITagChoice Choice(string name)
        => library.CustomTags.Choices.Single(x => x.Choice.Name == name).Choice;

    private IGameEntry Game(string name)
        => library.Games.Single(x => x.Name == name);

    private IEnumerable<string> Names()
        => library.Games.Select(x => x.Name);
}
