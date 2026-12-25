namespace Markwardt.SteamCurator.Tests;

public sealed class DismissalStoreTests : IDisposable
{
    private readonly TestStorage storage = new();
    private readonly DismissalStore store;

    public DismissalStoreTests()
        => store = new(storage.Databases());

    [Fact]
    public async Task KeepsTheDismissedGamesOfEachAccountBetweenRuns()
    {
        await store.Set("User", 620, Dismissal.Avoided, TestContext.Current.CancellationToken);
        await store.Set("User", 10, Dismissal.Avoided, TestContext.Current.CancellationToken);
        await store.Set("User", 620, Dismissal.Avoided, TestContext.Current.CancellationToken);
        await store.Set("other", 7, Dismissal.Avoided, TestContext.Current.CancellationToken);

        IReadOnlyDictionary<uint, Dismissal> saved = await new DismissalStore(storage.Databases()).Load("user", TestContext.Current.CancellationToken);

        Assert.Equal<uint>([10, 620], saved.Keys.Order());
        Assert.Equal<uint>([7], (await store.Load("other", TestContext.Current.CancellationToken)).Keys);
    }

    [Fact]
    public async Task BringingAGameBackForgetsIt()
    {
        await store.Set("user", 620, Dismissal.Avoided, TestContext.Current.CancellationToken);
        await store.Set("user", 10, Dismissal.Avoided, TestContext.Current.CancellationToken);

        await store.Set("user", 620, null, TestContext.Current.CancellationToken);
        await store.Set("user", 99, null, TestContext.Current.CancellationToken);

        Assert.Equal<uint>([10], (await store.Load("user", TestContext.Current.CancellationToken)).Keys);
    }

    [Fact]
    public async Task KeepsTheLevelEachGameIsDismissedAtAndMovesItBetweenThem()
    {
        await store.Set("user", 1, Dismissal.Avoided, TestContext.Current.CancellationToken);
        await store.Set("user", 2, Dismissal.Expelled, TestContext.Current.CancellationToken);
        await store.Set("user", 3, Dismissal.Avoided, TestContext.Current.CancellationToken);

        await store.Set("user", 3, Dismissal.Expelled, TestContext.Current.CancellationToken);
        await store.Set("user", 2, Dismissal.Avoided, TestContext.Current.CancellationToken);

        IReadOnlyDictionary<uint, Dismissal> saved = await new DismissalStore(storage.Databases()).Load("user", TestContext.Current.CancellationToken);
        Assert.Equal(new Dictionary<uint, Dismissal> { [1] = Dismissal.Avoided, [2] = Dismissal.Avoided, [3] = Dismissal.Expelled }, saved);

        await store.Set("user", 1, Dismissal.Passed, TestContext.Current.CancellationToken);
        await store.Set("user", 3, null, TestContext.Current.CancellationToken);

        Assert.Equal(
            new Dictionary<uint, Dismissal> { [1] = Dismissal.Passed, [2] = Dismissal.Avoided },
            await new DismissalStore(storage.Databases()).Load("user", TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task GamesSavedBeforeThereWereLevelsAreAvoided()
    {
        await storage.Databases().Run(
            "user",
            x => x.Execute("INSERT INTO documents (name, json) VALUES ($0, $1)", ["dismissed games", "[5,7]"]),
            TestContext.Current.CancellationToken);

        Assert.Equal(new Dictionary<uint, Dismissal> { [5] = Dismissal.Avoided, [7] = Dismissal.Avoided }, await store.Load("user", TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task HasNoGamesBeforeAnyAreSaved()
        => Assert.Empty(await store.Load("user", TestContext.Current.CancellationToken));

    [Theory]
    [InlineData("not json")]
    [InlineData("null")]
    [InlineData("""{"1":2}""")]
    [InlineData("""["x"]""")]
    public async Task DamagedDataIsReportedAndNeverWrittenOver(string content)
    {
        await storage.Databases().Run(
            "user",
            x => x.Execute("INSERT INTO documents (name, json) VALUES ($0, $1)", ["dismissed games", content]),
            TestContext.Current.CancellationToken);

        await Assert.ThrowsAsync<InvalidDataException>(() => store.Load("user", TestContext.Current.CancellationToken));
        await Assert.ThrowsAsync<InvalidDataException>(() => store.Set("user", 1, Dismissal.Avoided, TestContext.Current.CancellationToken));

        Assert.Equal(content, await storage.Databases().Run("user", x => x.Scalar("SELECT json FROM documents"), TestContext.Current.CancellationToken));
    }

    public void Dispose()
        => storage.Dispose();
}
