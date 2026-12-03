namespace Markwardt.SteamCurator.Tests;

public sealed class SessionStoreTests : IDisposable
{
    private readonly string root = Directory.CreateTempSubdirectory("steam-curator-tests-").FullName;
    private readonly string directory;
    private readonly SessionStore store;

    public SessionStoreTests()
    {
        directory = Path.Combine(root, "data");
        store = new(directory);
    }

    private CancellationToken Cancellation => TestContext.Current.CancellationToken;

    public void Dispose()
        => Directory.Delete(root, true);

    [Fact]
    public async Task LoadFindsNothingAtFirst()
        => Assert.Null(await store.Load(Cancellation));

    [Fact]
    public async Task SavedSessionSurvivesANewStore()
    {
        await store.Save(Session("first"), Cancellation);
        await store.Save(Session("second"), Cancellation);

        Assert.Equal(Session("second"), await new SessionStore(directory).Load(Cancellation));
        Assert.Single(Directory.GetFiles(directory));
    }

    [Fact]
    public async Task OnlyTheOwnerCanReadTheSession()
    {
        if (OperatingSystem.IsWindows())
        {
            Assert.Skip("Windows encrypts the file instead.");
            return;
        }

        await store.Save(Session("user"), Cancellation);

        Assert.Equal(UnixFileMode.UserRead | UnixFileMode.UserWrite, File.GetUnixFileMode(Path.Combine(directory, "session")));
        Assert.Equal(UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute, File.GetUnixFileMode(directory));
    }

    [Theory]
    [InlineData("not json")]
    [InlineData("{}")]
    [InlineData("""{"AccountName":"","RefreshToken":"token"}""")]
    [InlineData("""{"AccountName":"user","RefreshToken":null}""")]
    public async Task DamagedFileIsIgnored(string content)
    {
        Directory.CreateDirectory(directory);
        await File.WriteAllTextAsync(Path.Combine(directory, "session"), content, Cancellation);

        Assert.Null(await store.Load(Cancellation));
    }

    [Fact]
    public async Task DeleteForgetsTheSession()
    {
        await store.Save(Session("user"), Cancellation);

        await store.Delete(Cancellation);

        Assert.Null(await store.Load(Cancellation));
        Assert.Empty(Directory.GetFiles(directory));
    }

    [Fact]
    public async Task DeleteWithNothingSavedSucceeds()
        => await store.Delete(Cancellation);

    private SteamSession Session(string name)
        => new() { AccountName = name, RefreshToken = "token" };
}
