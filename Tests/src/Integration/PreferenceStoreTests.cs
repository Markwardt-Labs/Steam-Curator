namespace Markwardt.SteamCurator.Tests;

public sealed class PreferenceStoreTests : IDisposable
{
    private readonly TestStorage storage = new();
    private readonly PreferenceStore store;

    public PreferenceStoreTests()
        => store = new(storage.Databases());

    [Fact]
    public async Task HasTheDefaultsBeforeAnythingIsSaved()
        => Assert.False((await store.Load("user", TestContext.Current.CancellationToken)).OpensOnDetails);

    [Fact]
    public async Task KeepsEachAccountsPreferencesBetweenRuns()
    {
        await store.Save("User", new() { OpensOnDetails = true }, TestContext.Current.CancellationToken);
        await store.Save("other", new() { OpensOnDetails = false }, TestContext.Current.CancellationToken);

        Assert.True((await new PreferenceStore(storage.Databases()).Load("user", TestContext.Current.CancellationToken)).OpensOnDetails);
        Assert.False((await store.Load("other", TestContext.Current.CancellationToken)).OpensOnDetails);

        await store.Save("user", new() { OpensOnDetails = false }, TestContext.Current.CancellationToken);

        Assert.False((await store.Load("user", TestContext.Current.CancellationToken)).OpensOnDetails);
    }

    [Theory]
    [InlineData("not json")]
    [InlineData("null")]
    [InlineData("""{"OpensOnDetails":"x"}""")]
    public async Task DamagedDataIsReportedAndNeverWrittenOver(string content)
    {
        await storage.Databases().Run(
            "user",
            x => x.Execute("INSERT INTO documents (name, json) VALUES ($0, $1)", ["preferences", content]),
            TestContext.Current.CancellationToken);

        await Assert.ThrowsAsync<InvalidDataException>(() => store.Load("user", TestContext.Current.CancellationToken));
        await Assert.ThrowsAsync<InvalidDataException>(() => store.Save("user", new() { OpensOnDetails = true }, TestContext.Current.CancellationToken));

        Assert.Equal(content, await storage.Databases().Run("user", x => x.Scalar("SELECT json FROM documents"), TestContext.Current.CancellationToken));
    }

    public void Dispose()
        => storage.Dispose();
}
