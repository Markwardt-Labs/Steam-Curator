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
            IncludedOwnership = GameOwnership.Owned | GameOwnership.Shared,
            ExcludedOwnership = GameOwnership.Wishlisted,
            IncludedTags = [new() { Id = 1, Name = "Action" }],
            ExcludedTags = [new() { Id = 3, Name = "Horror" }],
            IncludedTraits = GameTraits.SinglePlayer | GameTraits.CoOp,
            ExcludedTraits = GameTraits.Adult
        };
        await store.Save("User", defaults, TestContext.Current.CancellationToken);
        await store.Save("other", new() { IncludedTraits = GameTraits.Multiplayer }, TestContext.Current.CancellationToken);

        FilterDefaults saved = await new DefaultsStore(directory).Load("user", TestContext.Current.CancellationToken);

        Assert.Equal(defaults.IncludedOwnership, saved.IncludedOwnership);
        Assert.Equal(defaults.ExcludedOwnership, saved.ExcludedOwnership);
        Assert.Equal(defaults.IncludedTags, saved.IncludedTags);
        Assert.Equal(defaults.ExcludedTags, saved.ExcludedTags);
        Assert.Equal(defaults.IncludedTraits, saved.IncludedTraits);
        Assert.Equal(defaults.ExcludedTraits, saved.ExcludedTraits);
        Assert.Equal(GameTraits.Multiplayer, (await store.Load("other", TestContext.Current.CancellationToken)).IncludedTraits);
    }

    [Fact]
    public async Task KeepsTheAppraisalRatingReleaseAndPriceFilters()
    {
        FilterDefaults defaults = new()
        {
            Appraisals = new() { Minimum = Appraisal.Like },
            Rating = new() { Minimum = 70, Maximum = 90 },
            Release = new() { From = new(2020, 1, 2), To = new(2021, 3, 4) },
            Price = new() { Maximum = 9.99m }
        };
        await store.Save("user", defaults, TestContext.Current.CancellationToken);
        await store.Save("other", new() { Release = new() { Period = ReleasePeriod.Upcoming } }, TestContext.Current.CancellationToken);

        FilterDefaults saved = await new DefaultsStore(directory).Load("user", TestContext.Current.CancellationToken);

        Assert.Equal(defaults.Appraisals, saved.Appraisals);
        Assert.Equal(defaults.Rating, saved.Rating);
        Assert.Equal(defaults.Release, saved.Release);
        Assert.Equal(defaults.Price, saved.Price);
        Assert.Equal(ReleasePeriod.Upcoming, (await store.Load("other", TestContext.Current.CancellationToken)).Release.Period);
    }

    [Fact]
    public async Task ReadsDefaultsSavedWithOnlyTagsAndTraits()
    {
        Directory.CreateDirectory(directory);
        string earlier = """{"user":{"IncludedTags":[{"Id":1,"Name":"Action"}],"ExcludedTags":[],"IncludedTraits":4,"ExcludedTraits":0}}""";
        await File.WriteAllTextAsync(Path.Combine(directory, "defaults.json"), earlier, TestContext.Current.CancellationToken);

        FilterDefaults saved = await store.Load("user", TestContext.Current.CancellationToken);

        Assert.Equal("Action", saved.IncludedTags.Single().Name);
        Assert.True(saved.Appraisals.IsEmpty && saved.Rating.IsEmpty && saved.Release.IsEmpty && saved.Price.IsEmpty);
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
    [InlineData("""{"user":{"Appraisals":null}}""")]
    [InlineData("""{"user":{"Rating":null}}""")]
    [InlineData("""{"user":{"Release":null}}""")]
    [InlineData("""{"user":{"Price":null}}""")]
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
