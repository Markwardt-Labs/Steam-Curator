namespace Markwardt.SteamCurator.Tests;

public sealed class CustomTagStoreTests : IDisposable
{
    private readonly TestStorage storage = new();
    private readonly CustomTagStore store;

    public CustomTagStoreTests()
        => store = Create();

    [Fact]
    public async Task KeepsTagsForEachAccountBetweenRuns()
    {
        CustomTagSet tags = new()
        {
            Tags = [new() { Id = 1, Name = "Cozy" }, new() { Id = 4, Name = "Later" }],
            Games = new Dictionary<uint, IReadOnlyList<int>> { [620] = [1, 4] },
            NextId = 5
        };
        await store.Save("User", tags, TestContext.Current.CancellationToken);
        await store.Save("other", new() { Tags = [new() { Id = 1, Name = "Theirs" }] }, TestContext.Current.CancellationToken);

        CustomTagSet saved = await Create().Load("user", TestContext.Current.CancellationToken);

        Assert.Equal(tags.Tags, saved.Tags);
        Assert.Equal([1, 4], Assert.Single(saved.Games).Value);
        Assert.Equal(5, saved.NextId);
        Assert.Equal("Theirs", (await store.Load("other", TestContext.Current.CancellationToken)).Tags.Single().Name);
    }

    [Fact]
    public async Task NothingSavedLoadsAsNoTags()
    {
        CustomTagSet tags = await store.Load("user", TestContext.Current.CancellationToken);

        Assert.Empty(tags.Tags);
        Assert.Empty(tags.Games);
    }

    [Theory]
    [InlineData("not json")]
    [InlineData("")]
    [InlineData("null")]
    [InlineData("""{"user":null}""")]
    [InlineData("""{"user":{"Tags":null}}""")]
    [InlineData("""{"user":{"Games":null}}""")]
    [InlineData("""{"user":{"Tags":[null]}}""")]
    [InlineData("""{"user":{"Tags":[{"Id":1}]}}""")]
    [InlineData("""{"user":{"Tags":[{"Id":1,"Name":null}]}}""")]
    [InlineData("""{"user":{"Games":{"1":null}}}""")]
    public async Task ADamagedEarlierFileIsReportedAndNeverWrittenOver(string content)
    {
        await storage.Write("custom-tags.json", content);

        await Assert.ThrowsAsync<InvalidDataException>(() => store.Load("user", TestContext.Current.CancellationToken));
        await Assert.ThrowsAsync<InvalidDataException>(() => store.Save("user", new(), TestContext.Current.CancellationToken));

        Assert.Equal(content, await storage.Read("custom-tags.json"));
    }

    [Fact]
    public async Task EarlierTagsAreBroughtInOnceAndTheirFileKept()
    {
        string earlier = """{"user":{"Tags":[{"Id":1,"Name":"Cozy"}],"Games":{"620":[1]},"NextId":2}}""";
        await storage.Write("custom-tags.json", earlier);

        CustomTagSet tags = await store.Load("User", TestContext.Current.CancellationToken);

        Assert.Equal("Cozy", tags.Tags.Single().Name);
        Assert.Equal([1], tags.Games[620]);
        await store.Save("user", new(), TestContext.Current.CancellationToken);
        Assert.Empty((await Create().Load("user", TestContext.Current.CancellationToken)).Tags);
        Assert.Equal(earlier, await storage.Read("custom-tags.json"));
    }

    [Fact]
    public async Task DamagedSavedTagsAreReportedAndNeverWrittenOver()
    {
        await store.Save("user", new(), TestContext.Current.CancellationToken);
        AccountDatabases databases = storage.Databases();
        await databases.Run("user", x => x.Execute("""UPDATE documents SET json = '{"Tags":null}'"""), TestContext.Current.CancellationToken);

        await Assert.ThrowsAsync<InvalidDataException>(() => store.Load("user", TestContext.Current.CancellationToken));
        await Assert.ThrowsAsync<InvalidDataException>(() => store.Save("user", new(), TestContext.Current.CancellationToken));

        Assert.Equal("""{"Tags":null}""", await databases.Run("user", x => x.Scalar("SELECT json FROM documents"), TestContext.Current.CancellationToken));
    }

    public void Dispose()
        => storage.Dispose();

    private CustomTagStore Create()
        => new(storage.Databases(), storage.Earlier());
}
