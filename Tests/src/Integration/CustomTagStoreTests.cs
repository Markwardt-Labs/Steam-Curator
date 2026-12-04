namespace Markwardt.SteamCurator.Tests;

public sealed class CustomTagStoreTests : IDisposable
{
    private readonly string directory = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName());
    private readonly CustomTagStore store;

    public CustomTagStoreTests()
        => store = new(directory);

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

        CustomTagSet saved = await new CustomTagStore(directory).Load("user", TestContext.Current.CancellationToken);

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
    public async Task ADamagedFileIsReportedAndNeverWrittenOver(string content)
    {
        Directory.CreateDirectory(directory);
        string path = Path.Combine(directory, "custom-tags.json");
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
