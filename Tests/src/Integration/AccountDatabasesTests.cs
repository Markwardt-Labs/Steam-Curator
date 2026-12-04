namespace Markwardt.SteamCurator.Tests;

public sealed class AccountDatabasesTests : IDisposable
{
    private readonly TestStorage storage = new();
    private readonly AccountDatabases databases;

    public AccountDatabasesTests()
        => databases = storage.Databases();

    [Fact]
    public async Task EachAccountHasADatabaseOfItsOwnWhateverTheCaseOfItsName()
    {
        await databases.Run("User", x => x.SetMeta("who", "first"), TestContext.Current.CancellationToken);
        await databases.Run("other", x => x.SetMeta("who", "second"), TestContext.Current.CancellationToken);

        Assert.Equal("first", await storage.Databases().Run("user", x => x.Meta("who"), TestContext.Current.CancellationToken));
        Assert.Equal("second", await databases.Run("OTHER", x => x.Meta("who"), TestContext.Current.CancellationToken));
        Assert.Equal(["account-other.db", "account-user.db"], Files().Where(x => x.EndsWith(".db", StringComparison.Ordinal)).Order());
    }

    [Fact]
    public async Task ANameCannotPlaceItsDatabaseElsewhere()
    {
        await databases.Run("../A b", x => x.SetMeta("who", "odd"), TestContext.Current.CancellationToken);

        Assert.Contains("account-~002e~002e~002fa~0020b.db", Files());
    }

    [Fact]
    public async Task OnlyTheUserCanReadADatabase()
    {
        if (OperatingSystem.IsWindows())
        {
            return;
        }

        await databases.Run("user", x => x.SetMeta("who", "me"), TestContext.Current.CancellationToken);
        databases.Use("user");

        UnixFileMode own = UnixFileMode.UserRead | UnixFileMode.UserWrite;
        foreach (string file in Directory.GetFiles(storage.PathOf("accounts")))
        {
            Assert.Equal(own, File.GetUnixFileMode(file));
        }

        Assert.Equal(own | UnixFileMode.UserExecute, File.GetUnixFileMode(storage.PathOf("accounts")));
        Assert.Equal(own | UnixFileMode.UserExecute, File.GetUnixFileMode(storage.Folder));
    }

    [Fact]
    public async Task ADamagedDatabaseIsReportedAndLeftAsItIsAndUsedOnceReplaced()
    {
        string content = new('x', 200);
        await storage.Write("accounts/account-user.db", content);

        InvalidDataException exception = await Assert.ThrowsAsync<InvalidDataException>(() => databases.Run("user", x => x.Meta("who"), TestContext.Current.CancellationToken));

        Assert.Contains("account-user.db", exception.Message);
        Assert.Equal(content, await storage.Read("accounts/account-user.db"));

        File.Delete(storage.PathOf("accounts/account-user.db"));

        Assert.Null(await databases.Run("user", x => x.Meta("who"), TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task ADatabaseOfANewerVersionIsReportedAndLeftAsItIs()
    {
        await databases.Run("user", x => x.Execute("PRAGMA user_version = 99"), TestContext.Current.CancellationToken);

        InvalidDataException exception = await Assert.ThrowsAsync<InvalidDataException>(() => databases.Run("user", x => x.Meta("who"), TestContext.Current.CancellationToken));

        Assert.Contains("newer version", exception.Message);
        using SqliteConnection connection = new($"Data Source={storage.PathOf("accounts/account-user.db")};Pooling=False");
        connection.Open();
        Assert.Equal(99L, connection.Scalar("PRAGMA user_version"));
    }

    [Fact]
    public async Task ChangesMadeTogetherAreAllKeptOrNone()
    {
        await Assert.ThrowsAsync<InvalidOperationException>(() => databases.Run(
            "user",
            x => x.Transact(() =>
            {
                x.SetMeta("who", "me");
                throw new InvalidOperationException();
            }),
            TestContext.Current.CancellationToken));

        Assert.Null(await databases.Run("user", x => x.Meta("who"), TestContext.Current.CancellationToken));
    }

    [Fact]
    public void TheAccountInUseIsKnownUntilClosed()
    {
        Assert.Null(databases.Current);

        databases.Use("user");
        Assert.Equal("user", databases.Current);

        databases.Close();
        databases.Close();
        Assert.Null(databases.Current);
    }

    public void Dispose()
        => storage.Dispose();

    private string[] Files()
        => [.. Directory.GetFiles(storage.PathOf("accounts")).Select(x => Path.GetFileName(x))];
}
