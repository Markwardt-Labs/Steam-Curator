namespace Markwardt.SteamCurator.Tests;

public sealed class AppraisalStoreTests : IDisposable
{
    private readonly TestStorage storage = new();
    private readonly AppraisalStore store;

    public AppraisalStoreTests()
        => store = Create();

    [Fact]
    public async Task KeepsAppraisalsForEachAccountBetweenRuns()
    {
        await store.Set("User", 620, Appraisal.Favorite, TestContext.Current.CancellationToken);
        await store.Set("User", 400, Appraisal.Hate, TestContext.Current.CancellationToken);
        await store.Set("other", 620, Appraisal.Dislike, TestContext.Current.CancellationToken);

        IReadOnlyDictionary<uint, Appraisal> saved = await Create().Load("user", TestContext.Current.CancellationToken);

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
    public async Task ADamagedEarlierFileIsReportedAndNeverWrittenOverAndReadOnceRepaired(string content)
    {
        await storage.Write("appraisals.json", content);

        await Assert.ThrowsAsync<InvalidDataException>(() => store.Load("user", TestContext.Current.CancellationToken));
        await Assert.ThrowsAsync<InvalidDataException>(() => store.Set("user", 1, Appraisal.Like, TestContext.Current.CancellationToken));

        Assert.Equal(content, await storage.Read("appraisals.json"));

        await storage.Write("appraisals.json", """{"user":{"2":"Love"}}""");

        Assert.Equal(Appraisal.Love, (await store.Load("user", TestContext.Current.CancellationToken))[2]);
    }

    [Fact]
    public async Task EarlierAppraisalsAreBroughtInOnceAndTheirFileKept()
    {
        string earlier = """{"user":{"1":"Like","2":"Hate"},"other":{"3":"Love"}}""";
        await storage.Write("appraisals.json", earlier);

        Assert.Equal([1u, 2u], (await store.Load("User", TestContext.Current.CancellationToken)).Keys.Order());
        await store.Set("user", 1, null, TestContext.Current.CancellationToken);

        Assert.Equal([2u], (await Create().Load("user", TestContext.Current.CancellationToken)).Keys);
        Assert.Equal([3u], (await store.Load("other", TestContext.Current.CancellationToken)).Keys);
        Assert.Equal(earlier, await storage.Read("appraisals.json"));
    }

    [Fact]
    public async Task ChangingAnAppraisalBeforeAnyIsReadKeepsTheEarlierOnes()
    {
        await storage.Write("appraisals.json", """{"user":{"1":"Like"}}""");

        await store.Set("user", 2, Appraisal.Love, TestContext.Current.CancellationToken);

        Assert.Equal([1u, 2u], (await store.Load("user", TestContext.Current.CancellationToken)).Keys.Order());
    }

    [Fact]
    public async Task UnknownAppraisalsAreSkippedButKept()
    {
        await storage.Write("appraisals.json", """{"user":{"1":"Adore","2":"Like","3":"9"}}""");

        Assert.Equal([2u], (await store.Load("user", TestContext.Current.CancellationToken)).Keys);
        await store.Set("user", 4, Appraisal.Love, TestContext.Current.CancellationToken);

        object? kept = await storage.Databases().Run("user", x => x.Scalar("SELECT appraisal FROM appraisals WHERE app_id = 1"), TestContext.Current.CancellationToken);
        Assert.Equal("Adore", kept);
    }

    public void Dispose()
        => storage.Dispose();

    private AppraisalStore Create()
        => new(storage.Databases(), storage.Earlier());
}
