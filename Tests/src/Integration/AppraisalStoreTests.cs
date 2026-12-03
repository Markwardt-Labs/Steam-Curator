namespace Markwardt.SteamCurator.Tests;

public sealed class AppraisalStoreTests : IDisposable
{
    private readonly string directory = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName());
    private readonly AppraisalStore store;

    public AppraisalStoreTests()
        => store = new(directory);

    [Fact]
    public async Task KeepsAppraisalsForEachAccountBetweenRuns()
    {
        await store.Set("User", 620, Appraisal.Favorite, TestContext.Current.CancellationToken);
        await store.Set("User", 400, Appraisal.Hate, TestContext.Current.CancellationToken);
        await store.Set("other", 620, Appraisal.Dislike, TestContext.Current.CancellationToken);

        IReadOnlyDictionary<uint, Appraisal> saved = await new AppraisalStore(directory).Load("user", TestContext.Current.CancellationToken);

        Assert.Equal(2, saved.Count);
        Assert.Equal(Appraisal.Favorite, saved[620]);
        Assert.Equal(Appraisal.Hate, saved[400]);
    }

    [Fact]
    public async Task RemovingAnAppraisalForgetsIt()
    {
        await store.Set("user", 620, Appraisal.Like, TestContext.Current.CancellationToken);

        await store.Set("user", 620, null, TestContext.Current.CancellationToken);

        Assert.Empty(await store.Load("user", TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task NothingSavedLoadsAsNothing()
        => Assert.Empty(await store.Load("user", TestContext.Current.CancellationToken));

    [Fact]
    public async Task SavingManyAtOnceLosesNone()
    {
        await Task.WhenAll(Enumerable.Range(1, 40).Select(x => store.Set("user", (uint)x, Appraisal.Like, TestContext.Current.CancellationToken)));

        Assert.Equal(40, (await store.Load("user", TestContext.Current.CancellationToken)).Count);
    }

    [Theory]
    [InlineData("not json")]
    [InlineData("")]
    [InlineData("null")]
    public async Task ADamagedFileIsReportedAndNeverWrittenOver(string content)
    {
        Directory.CreateDirectory(directory);
        string path = Path.Combine(directory, "appraisals.json");
        await File.WriteAllTextAsync(path, content, TestContext.Current.CancellationToken);

        await Assert.ThrowsAsync<InvalidDataException>(() => store.Load("user", TestContext.Current.CancellationToken));
        await Assert.ThrowsAsync<InvalidDataException>(() => store.Set("user", 1, Appraisal.Like, TestContext.Current.CancellationToken));

        Assert.Equal(content, await File.ReadAllTextAsync(path, TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task UnknownAppraisalsAreSkippedButKept()
    {
        Directory.CreateDirectory(directory);
        string path = Path.Combine(directory, "appraisals.json");
        await File.WriteAllTextAsync(path, """{"user":{"1":"Adore","2":"Like","3":"9"}}""", TestContext.Current.CancellationToken);

        Assert.Equal([2u], (await store.Load("user", TestContext.Current.CancellationToken)).Keys);
        await store.Set("user", 4, Appraisal.Love, TestContext.Current.CancellationToken);

        Assert.Contains("Adore", await File.ReadAllTextAsync(path, TestContext.Current.CancellationToken));
    }

    public void Dispose()
    {
        if (Directory.Exists(directory))
        {
            Directory.Delete(directory, true);
        }
    }
}
