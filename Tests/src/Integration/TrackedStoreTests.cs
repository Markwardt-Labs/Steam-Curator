namespace Markwardt.SteamCurator.Tests;

public sealed class TrackedStoreTests : IDisposable
{
    private readonly TestStorage storage = new();
    private readonly TrackedStore store;

    public TrackedStoreTests()
        => store = Create();

    [Fact]
    public async Task KeepsTheLevelOfTrackedGamesForEachAccountBetweenRuns()
    {
        await store.Set("User", 620, Tracking.Priority, TestContext.Current.CancellationToken);
        await store.Set("User", 10, Tracking.Backburner, TestContext.Current.CancellationToken);
        await store.Set("User", 5, Tracking.Tracked, TestContext.Current.CancellationToken);
        await store.Set("User", 620, Tracking.Priority, TestContext.Current.CancellationToken);
        await store.Set("other", 7, Tracking.Backburner, TestContext.Current.CancellationToken);

        IReadOnlyDictionary<uint, Tracking> saved = await Create().Load("user", TestContext.Current.CancellationToken);

        Assert.Equal(new Dictionary<uint, Tracking> { [5] = Tracking.Tracked, [10] = Tracking.Backburner, [620] = Tracking.Priority }, saved);
        Assert.Equal(Tracking.Backburner, Assert.Single(await store.Load("other", TestContext.Current.CancellationToken)).Value);
    }

    [Fact]
    public async Task ChangingALevelReplacesIt()
    {
        await store.Set("user", 620, Tracking.Backburner, TestContext.Current.CancellationToken);

        await store.Set("user", 620, Tracking.Priority, TestContext.Current.CancellationToken);

        Assert.Equal(Tracking.Priority, Assert.Single(await store.Load("user", TestContext.Current.CancellationToken)).Value);
    }

    [Fact]
    public async Task StoppingTrackingAGameForgetsIt()
    {
        await store.Set("user", 620, Tracking.Priority, TestContext.Current.CancellationToken);
        await store.Set("user", 10, Tracking.Backburner, TestContext.Current.CancellationToken);

        await store.Set("user", 620, null, TestContext.Current.CancellationToken);
        await store.Set("user", 99, null, TestContext.Current.CancellationToken);

        Assert.Equal([10u], (await store.Load("user", TestContext.Current.CancellationToken)).Keys);
    }

    [Fact]
    public async Task NothingSavedLoadsAsNoTrackedGames()
        => Assert.Empty(await store.Load("user", TestContext.Current.CancellationToken));

    [Fact]
    public async Task GamesTrackedBeforeThereWereLevelsAreTrackedOnTheBackburner()
    {
        await Write("tracked games", "[620,10,620]");

        Assert.Equal(
            new Dictionary<uint, Tracking> { [620] = Tracking.Backburner, [10] = Tracking.Backburner },
            await store.Load("user", TestContext.Current.CancellationToken));

        await store.Set("user", 10, Tracking.Priority, TestContext.Current.CancellationToken);

        Assert.Equal(
            new Dictionary<uint, Tracking> { [10] = Tracking.Priority, [620] = Tracking.Backburner },
            await store.Load("user", TestContext.Current.CancellationToken));
    }

    [Theory]
    [InlineData("not json")]
    [InlineData("null")]
    [InlineData("[1]")]
    [InlineData("""{"1":"Urgent"}""")]
    [InlineData("""{"1":null}""")]
    [InlineData("""{"1":7}""")]
    [InlineData("""{"x":"Priority"}""")]
    public async Task DamagedDataIsReportedAndNeverWrittenOver(string content)
    {
        await Write("tracking", content);

        await Assert.ThrowsAsync<InvalidDataException>(() => store.Load("user", TestContext.Current.CancellationToken));
        await Assert.ThrowsAsync<InvalidDataException>(() => store.Set("user", 1, Tracking.Priority, TestContext.Current.CancellationToken));

        Assert.Equal(content, await storage.Databases().Run("user", x => x.Scalar("SELECT json FROM documents"), TestContext.Current.CancellationToken));
    }

    public void Dispose()
        => storage.Dispose();

    private Task Write(string name, string content)
        => storage.Databases().Run(
            "user",
            x => x.Execute("INSERT INTO documents (name, json) VALUES ($0, $1)", [name, content]),
            TestContext.Current.CancellationToken);

    private TrackedStore Create()
        => new(storage.Databases());
}
