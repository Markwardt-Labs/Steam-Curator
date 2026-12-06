namespace Markwardt.SteamCurator.Tests;

public sealed class TrackedStoreTests : IDisposable
{
    private readonly TestStorage storage = new();
    private readonly TrackedStore store;

    public TrackedStoreTests()
        => store = Create();

    [Fact]
    public async Task KeepsTrackedGamesForEachAccountBetweenRuns()
    {
        await store.Set("User", 620, true, TestContext.Current.CancellationToken);
        await store.Set("User", 10, true, TestContext.Current.CancellationToken);
        await store.Set("User", 620, true, TestContext.Current.CancellationToken);
        await store.Set("other", 7, true, TestContext.Current.CancellationToken);

        Assert.Equal([10u, 620u], (await Create().Load("user", TestContext.Current.CancellationToken)).Order());
        Assert.Equal([7u], await store.Load("other", TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task StoppingTrackingAGameForgetsIt()
    {
        await store.Set("user", 620, true, TestContext.Current.CancellationToken);
        await store.Set("user", 10, true, TestContext.Current.CancellationToken);

        await store.Set("user", 620, false, TestContext.Current.CancellationToken);
        await store.Set("user", 99, false, TestContext.Current.CancellationToken);

        Assert.Equal([10u], await store.Load("user", TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task NothingSavedLoadsAsNoTrackedGames()
        => Assert.Empty(await store.Load("user", TestContext.Current.CancellationToken));

    [Theory]
    [InlineData("not json")]
    [InlineData("null")]
    [InlineData("""{"a":1}""")]
    [InlineData("[null]")]
    [InlineData("[-1]")]
    public async Task DamagedDataIsReportedAndNeverWrittenOver(string content)
    {
        IAccountDatabases databases = storage.Databases();
        await databases.Run(
            "user",
            x => x.Execute("INSERT INTO documents (name, json) VALUES ('tracked games', $0)", [content]),
            TestContext.Current.CancellationToken);

        await Assert.ThrowsAsync<InvalidDataException>(() => store.Load("user", TestContext.Current.CancellationToken));
        await Assert.ThrowsAsync<InvalidDataException>(() => store.Set("user", 1, true, TestContext.Current.CancellationToken));

        Assert.Equal(content, await databases.Run("user", x => x.Scalar("SELECT json FROM documents"), TestContext.Current.CancellationToken));
    }

    public void Dispose()
        => storage.Dispose();

    private TrackedStore Create()
        => new(storage.Databases());
}
