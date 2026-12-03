namespace Markwardt.SteamCurator.Tests;

public sealed class DefaultsStoreTests : IDisposable
{
    private readonly string directory = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName());
    private readonly DefaultsStore store;

    public DefaultsStoreTests()
        => store = new(directory);

    [Fact]
    public async Task KeepsDefaultsForEachAccountBetweenRuns()
    {
        FilterDefaults defaults = new()
        {
            IncludedTags = [new() { Id = 1, Name = "Action" }],
            ExcludedTags = [new() { Id = 3, Name = "Horror" }],
            IncludedTraits = GameTraits.SinglePlayer | GameTraits.CoOp,
            ExcludedTraits = GameTraits.Adult
        };
        await store.Save("User", defaults, TestContext.Current.CancellationToken);
        await store.Save("other", new() { IncludedTraits = GameTraits.Multiplayer }, TestContext.Current.CancellationToken);

        FilterDefaults saved = await new DefaultsStore(directory).Load("user", TestContext.Current.CancellationToken);

        Assert.Equal(defaults.IncludedTags, saved.IncludedTags);
        Assert.Equal(defaults.ExcludedTags, saved.ExcludedTags);
        Assert.Equal(defaults.IncludedTraits, saved.IncludedTraits);
        Assert.Equal(defaults.ExcludedTraits, saved.ExcludedTraits);
        Assert.Equal(GameTraits.Multiplayer, (await store.Load("other", TestContext.Current.CancellationToken)).IncludedTraits);
    }

    [Fact]
    public async Task SavingReplacesAnAccountsDefaults()
    {
        await store.Save("user", new() { IncludedTraits = GameTraits.CoOp }, TestContext.Current.CancellationToken);

        await store.Save("user", new(), TestContext.Current.CancellationToken);

        Assert.True((await store.Load("user", TestContext.Current.CancellationToken)).IsEmpty);
    }

    [Fact]
    public async Task NothingSavedLoadsAsFilteringByNothing()
        => Assert.True((await store.Load("user", TestContext.Current.CancellationToken)).IsEmpty);

    [Theory]
    [InlineData("not json")]
    [InlineData("")]
    [InlineData("null")]
    [InlineData("""{"user":null}""")]
    [InlineData("""{"user":{"IncludedTags":null}}""")]
    [InlineData("""{"user":{"ExcludedTags":[null]}}""")]
    [InlineData("""{"user":{"IncludedTags":[{"Id":1,"Name":null}]}}""")]
    [InlineData("""{"user":{"IncludedTags":[{"Id":1}]}}""")]
    public async Task ADamagedFileIsReportedAndNeverWrittenOver(string content)
    {
        Directory.CreateDirectory(directory);
        string path = Path.Combine(directory, "defaults.json");
        await File.WriteAllTextAsync(path, content, TestContext.Current.CancellationToken);

        await Assert.ThrowsAsync<InvalidDataException>(() => store.Load("user", TestContext.Current.CancellationToken));
        await Assert.ThrowsAsync<InvalidDataException>(() => store.Save("user", new(), TestContext.Current.CancellationToken));

        Assert.Equal(content, await File.ReadAllTextAsync(path, TestContext.Current.CancellationToken));
    }

    public void Dispose()
    {
        if (Directory.Exists(directory))
        {
            Directory.Delete(directory, true);
        }
    }
}
