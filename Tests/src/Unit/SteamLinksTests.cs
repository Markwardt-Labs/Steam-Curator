namespace Markwardt.SteamCurator.Tests;

public sealed class SteamLinksTests
{
    private readonly Mock<IUriOpener> opener = new();
    private readonly SteamLinks links;

    public SteamLinksTests()
    {
        opener.Setup(x => x.Open(It.IsAny<string>())).Returns(Task.CompletedTask);
        links = new(opener.Object);
    }

    [Theory]
    [InlineData("Play", "steam://run/620")]
    [InlineData("Install", "steam://install/620")]
    [InlineData("Uninstall", "steam://uninstall/620")]
    [InlineData("Verify", "steam://validate/620")]
    [InlineData("ShowInLibrary", "steam://nav/games/details/620")]
    [InlineData("ShowStore", "steam://store/620")]
    [InlineData("ShowCommunity", "steam://url/GameHub/620")]
    [InlineData("ShowProperties", "steam://gameproperties/620")]
    public async Task AsksSteamThroughItsLinks(string action, string expected)
    {
        await links.Run(Enum.Parse<SteamAction>(action), 620);

        opener.Verify(x => x.Open(expected), Times.Once);
    }

    [Theory]
    [InlineData("OpenFolder")]
    [InlineData("OpenPrefix")]
    public async Task FoldersAreNotOpenedWithALink(string action)
    {
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => links.Run(Enum.Parse<SteamAction>(action), 620));

        opener.Verify(x => x.Open(It.IsAny<string>()), Times.Never);
    }

    [Fact]
    public async Task OpensAFolderThatIsThere()
    {
        string folder = Path.GetTempPath();

        await links.OpenFolder(folder);

        opener.Verify(x => x.Open(folder), Times.Once);
    }

    [Fact]
    public async Task SaysWhenAFolderIsGone()
    {
        SteamClientException exception = await Assert.ThrowsAsync<SteamClientException>(() => links.OpenFolder(Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"))));

        Assert.Contains("not there", exception.Message);
        opener.Verify(x => x.Open(It.IsAny<string>()), Times.Never);
    }

    [Fact]
    public async Task PassesOnAFailureToOpenALink()
    {
        opener.Setup(x => x.Open(It.IsAny<string>())).ThrowsAsync(new SteamClientException("Nothing opens it."));

        SteamClientException exception = await Assert.ThrowsAsync<SteamClientException>(() => links.Run(SteamAction.Play, 620));

        Assert.Equal("Nothing opens it.", exception.Message);
    }
}
