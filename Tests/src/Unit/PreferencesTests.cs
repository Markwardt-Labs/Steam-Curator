namespace Markwardt.SteamCurator.Tests;

public sealed class PreferencesTests
{
    private readonly TestLibrary test = new();
    private readonly LibraryViewModel library;

    public PreferencesTests()
    {
        test.Add(1, "Alpha");
        library = test.Create();
    }

    [Fact]
    public async Task GamesOpenOnTheOverviewUnlessTheDetailsAreChosen()
    {
        await Open();
        Assert.False(library.OpensOnDetails);

        library.Games[0].OpenCommand.Execute(null);

        Assert.True(library.Details!.IsOverviewShown);
        Assert.False(library.Details.IsDetailsShown);
        test.PreferenceStore.Verify(x => x.Save(It.IsAny<string>(), It.IsAny<Preferences>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task ChoosingTheDetailsOpensEveryGameThereAndSavesTheChoice()
    {
        await Open();

        library.OpensOnDetails = true;
        library.Games[0].OpenCommand.Execute(null);

        Assert.True(library.Details!.IsDetailsShown);
        Assert.True(test.Preferences.OpensOnDetails);

        library.CloseDetailsCommand.Execute(null);
        library.OpensOnDetails = false;
        library.Games[0].OpenCommand.Execute(null);

        Assert.True(library.Details!.IsOverviewShown);
        Assert.False(test.Preferences.OpensOnDetails);
    }

    [Fact]
    public async Task ChangingTheChoiceLeavesAScreenAlreadyOpenAsItIs()
    {
        await Open();
        library.Games[0].OpenCommand.Execute(null);

        library.OpensOnDetails = true;

        Assert.True(library.Details!.IsOverviewShown);
    }

    [Fact]
    public async Task TheSavedChoiceIsReadWhenTheAccountIsOpened()
    {
        test.Preferences = new() { OpensOnDetails = true };

        await Open();

        Assert.True(library.OpensOnDetails);
        test.PreferenceStore.Verify(x => x.Save(It.IsAny<string>(), It.IsAny<Preferences>(), It.IsAny<CancellationToken>()), Times.Never);
        library.Games[0].OpenCommand.Execute(null);
        Assert.True(library.Details!.IsDetailsShown);
    }

    [Fact]
    public async Task ClosingTheLibraryForgetsTheChoiceWithoutSavingIt()
    {
        test.Preferences = new() { OpensOnDetails = true };
        await Open();

        library.Close();

        Assert.False(library.OpensOnDetails);
        Assert.True(test.Preferences.OpensOnDetails);
        test.PreferenceStore.Verify(x => x.Save(It.IsAny<string>(), It.IsAny<Preferences>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task UnreadablePreferencesAreReportedAndTheDefaultsUsed()
    {
        test.PreferenceStore.Setup(x => x.Load("user", It.IsAny<CancellationToken>())).ThrowsAsync(new InvalidDataException("Damaged."));

        await Open();

        Assert.Equal("Your preferences could not be read. Damaged.", library.ErrorMessage);
        Assert.False(library.OpensOnDetails);

        library.OpensOnDetails = true;

        test.PreferenceStore.Verify(x => x.Save(It.IsAny<string>(), It.IsAny<Preferences>(), It.IsAny<CancellationToken>()), Times.Never);
        Assert.Single(library.Games);
    }

    [Fact]
    public async Task AChoiceThatCannotBeSavedIsReportedButStillUsed()
    {
        await Open();
        test.PreferenceStore.Setup(x => x.Save("user", It.IsAny<Preferences>(), It.IsAny<CancellationToken>())).ThrowsAsync(new IOException("Disk full."));

        library.OpensOnDetails = true;

        Assert.Equal("Your preferences could not be saved. Disk full.", library.ErrorMessage);
        library.Games[0].OpenCommand.Execute(null);
        Assert.True(library.Details!.IsDetailsShown);
    }

    private Task Open()
    {
        test.Defaults = new() { IncludedOwnership = GameOwnership.Owned };
        test.Resumes(test.SignIn(new OwnedGame { AppId = 1, Name = "Alpha" }));
        return library.Open(test.Session);
    }
}
