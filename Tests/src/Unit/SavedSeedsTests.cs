namespace Markwardt.SteamCurator.Tests;

public sealed class SavedSeedsTests
{
    private readonly TestLibrary test = new();
    private readonly LibraryViewModel library;
    private readonly List<SavedSeeds> saves = [];

    public SavedSeedsTests()
    {
        test.Add(1, "Alpha", tags: 1);
        test.SeedStore.Setup(x => x.Save("user", It.IsAny<SavedSeeds>(), It.IsAny<CancellationToken>()))
            .Returns((string _, SavedSeeds seeds, CancellationToken _) =>
            {
                saves.Add(seeds);
                test.Seeds = seeds;
                return Task.CompletedTask;
            });
        library = test.Create();
    }

    private INamedSettings Seeds => library.Recommendations.SavedSeeds;

    private ISeedGroup First => library.Recommendations.Seeds.Groups[0];

    [Fact]
    public async Task StartsWithOnlyTheDefaultSeedWhichCannotBeSavedOverRenamedOrDeleted()
    {
        await Open();

        Assert.Equal(["Default"], Seeds.Choices.Select(x => x.Name));
        Assert.Equal("seed", Seeds.Noun);
        Assert.False(Seeds.IsChanged);

        First.FewerCommand.Execute(null);

        Assert.True(Seeds.IsChanged);
        Assert.True(Seeds.SaveAsCommand.CanExecute(null));
        Assert.True(Seeds.RevertCommand.CanExecute(null));
        Assert.False(Seeds.SaveCommand.CanExecute(null));
        Assert.False(Seeds.RenameCommand.CanExecute(null));
        Assert.False(Seeds.DeleteCommand.CanExecute(null));

        Seeds.RevertCommand.Execute(null);

        Assert.False(Seeds.IsChanged);
        Assert.Equal(5, First.Draws);
    }

    [Fact]
    public async Task ASeedIsSavedUnderANameAndSwitchedTo()
    {
        await Open();
        First.FewerCommand.Execute(null);

        await SaveAs("Short");

        Assert.Equal("Short", Seeds.Name);
        Assert.False(Seeds.IsChanged);
        Assert.Null(library.Prompt);
        Assert.Equal(4, saves.Single().Named.Single().Setup.Groups[0].Draws);

        Choose("Default");
        Assert.Equal(5, First.Draws);
        Choose("Short");
        Assert.Equal(4, First.Draws);
        Assert.False(Seeds.IsChanged);
    }

    [Fact]
    public async Task ASeedIsSavedOverRenamedMadeTheDefaultAndDeleted()
    {
        await Open();
        await SaveAs("Mine");
        First.FewerCommand.Execute(null);

        Seeds.SaveCommand.Execute(null);
        Assert.Equal("Save the current groups and filters to “Mine”?", library.Prompt!.Message);
        await library.Prompt!.ConfirmCommand.ExecuteAsync(null);
        Assert.Equal(4, saves[^1].Named.Single().Setup.Groups[0].Draws);
        Assert.False(Seeds.IsChanged);

        Seeds.RenameCommand.Execute(null);
        Assert.Equal("Rename seed", library.Prompt!.Title);
        library.Prompt!.Name = "Theirs";
        await library.Prompt!.ConfirmCommand.ExecuteAsync(null);
        Assert.Equal("Theirs", Seeds.Name);

        Seeds.MakeDefaultCommand.Execute(null);
        Assert.Equal("Theirs", saves[^1].Start);

        Seeds.DeleteCommand.Execute(null);
        await library.Prompt!.ConfirmCommand.ExecuteAsync(null);
        Assert.Empty(saves[^1].Named);
        Assert.Null(saves[^1].Start);
        Assert.Equal("Default", Seeds.Name);
        Assert.Equal(5, First.Draws);
    }

    [Fact]
    public async Task ANameAlreadyInUseIsRefused()
    {
        await Open();
        await SaveAs("Mine");

        await SaveAs("mine");

        Assert.Equal("There is already a seed with that name.", library.Prompt!.ErrorMessage);
        Assert.Single(saves);
    }

    [Fact]
    public async Task TheSeedMadeTheDefaultIsSelectedWhenTheLibraryOpens()
    {
        test.Seeds = new() { Start = "Mine", Named = [new() { Name = "Mine", Setup = new() { Groups = [new() { Draws = 2 }] } }] };

        await Open();

        Assert.Equal("Mine", Seeds.Name);
        Assert.Equal(2, Assert.Single(library.Recommendations.Seeds.Groups).Draws);

        library.Close();

        Assert.Equal("Default", Seeds.Name);
        Assert.Equal(3, library.Recommendations.Seeds.Groups.Count);
    }

    [Fact]
    public async Task ASaveThatFailsIsReportedInTheQuestion()
    {
        await Open();
        test.SeedStore.Setup(x => x.Save("user", It.IsAny<SavedSeeds>(), It.IsAny<CancellationToken>())).ThrowsAsync(new IOException("Full."));

        await SaveAs("Mine");

        Assert.Equal("The seed could not be saved. Full.", library.Prompt!.ErrorMessage);
        Assert.Equal("Default", Seeds.Name);
    }

    [Fact]
    public async Task SeedsThatCannotBeReadAreReported()
    {
        test.SeedStore.Setup(x => x.Load("user", It.IsAny<CancellationToken>())).ThrowsAsync(new InvalidDataException("Damaged."));

        await Open();

        Assert.Contains("Your seeds could not be read. Damaged.", library.ErrorMessage);
        Assert.False(Seeds.IsLoaded);
    }

    private Task Open()
    {
        test.Resumes(test.SignIn(new OwnedGame { AppId = 1, Name = "Alpha" }));
        return library.Open(test.Session);
    }

    private void Choose(string name)
        => Seeds.Choices.Single(x => x.Name == name).ChooseCommand.Execute(null);

    private async Task SaveAs(string name)
    {
        Seeds.SaveAsCommand.Execute(null);
        library.Prompt!.Name = name;
        await library.Prompt!.ConfirmCommand.ExecuteAsync(null);
    }
}
