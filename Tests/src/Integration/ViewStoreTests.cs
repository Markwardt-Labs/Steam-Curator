namespace Markwardt.SteamCurator.Tests;

public sealed class ViewStoreTests : IDisposable
{
    private readonly TestStorage storage = new();
    private readonly ViewStore store;

    public ViewStoreTests()
        => store = Create();

    [Fact]
    public async Task KeepsViewsForEachAccountBetweenRuns()
    {
        FilterSet filters = new()
        {
            IncludedOwnership = GameOwnership.Owned | GameOwnership.Shared,
            ExcludedOwnership = GameOwnership.Backburner,
            IncludedTags = [new() { Id = 1, Name = "Action" }],
            ExcludedTags = [new() { Id = 3, Name = "Horror" }],
            IncludedTraits = GameTraits.SinglePlayer | GameTraits.CoOp,
            ExcludedTraits = GameTraits.Adult,
            IsDetailed = false
        };
        await store.Save("User", new() { Default = filters, Named = [new() { Name = "Backlog", Filters = filters }] }, TestContext.Current.CancellationToken);
        await store.Save("other", new() { Default = new() { IncludedTraits = GameTraits.Multiplayer } }, TestContext.Current.CancellationToken);

        SavedViews saved = await Create().Load("user", TestContext.Current.CancellationToken);

        SavedView named = Assert.Single(saved.Named);
        Assert.Equal("Backlog", named.Name);
        Assert.All([saved.Default, named.Filters], x =>
        {
            Assert.Equal(filters.IncludedOwnership, x.IncludedOwnership);
            Assert.Equal(filters.ExcludedOwnership, x.ExcludedOwnership);
            Assert.Equal(filters.IncludedTags, x.IncludedTags);
            Assert.Equal(filters.ExcludedTags, x.ExcludedTags);
            Assert.Equal(filters.IncludedTraits, x.IncludedTraits);
            Assert.Equal(filters.ExcludedTraits, x.ExcludedTraits);
            Assert.False(x.IsDetailed);
        });
        Assert.Equal(GameTraits.Multiplayer, (await store.Load("other", TestContext.Current.CancellationToken)).Default.IncludedTraits);
    }

    [Fact]
    public async Task KeepsTheAppraisalRatingReleaseAndPriceFilters()
    {
        FilterSet filters = new()
        {
            Sort = GameSort.ReleaseDate,
            Appraisals = new() { Minimum = Appraisal.Like },
            Rating = new() { Minimum = 70, Maximum = 90 },
            ReviewCount = new() { Minimum = 100, Maximum = 5000 },
            Release = new() { From = new(2020, 1, 2), To = new(2021, 3, 4) },
            Price = new() { Maximum = 9.99m }
        };
        await store.Save("user", new() { Default = filters }, TestContext.Current.CancellationToken);
        await store.Save("other", new() { Default = new() { Release = new() { Period = ReleasePeriod.Upcoming } } }, TestContext.Current.CancellationToken);

        FilterSet saved = (await Create().Load("user", TestContext.Current.CancellationToken)).Default;

        Assert.Equal(filters.Sort, saved.Sort);
        Assert.Equal(filters.Appraisals, saved.Appraisals);
        Assert.Equal(filters.Rating, saved.Rating);
        Assert.Equal(filters.ReviewCount, saved.ReviewCount);
        Assert.Equal(filters.Release, saved.Release);
        Assert.Equal(filters.Price, saved.Price);
        Assert.Equal(ReleasePeriod.Upcoming, (await store.Load("other", TestContext.Current.CancellationToken)).Default.Release.Period);
    }

    [Fact]
    public async Task EarlierDefaultFiltersBecomeTheDefaultViewUntilViewsAreSaved()
    {
        string earlier = """{"user":{"IncludedTags":[{"Id":1,"Name":"Action"}],"ExcludedTags":[],"IncludedTraits":4,"ExcludedTraits":0}}""";
        await storage.Write("defaults.json", earlier);

        SavedViews saved = await store.Load("User", TestContext.Current.CancellationToken);

        Assert.Equal("Action", saved.Default.IncludedTags.Single().Name);
        Assert.Equal(GameTraits.CoOp, saved.Default.IncludedTraits);
        Assert.True(saved.Default.IsDetailed);
        Assert.Empty(saved.Named);
        Assert.True((await store.Load("other", TestContext.Current.CancellationToken)).Default.IsEmpty);

        await store.Save("user", new(), TestContext.Current.CancellationToken);

        Assert.True((await store.Load("user", TestContext.Current.CancellationToken)).Default.IsEmpty);
        Assert.Equal(earlier, await storage.Read("defaults.json"));
    }

    [Fact]
    public async Task ViewsSavedWithFiltersThereNoLongerAreStillLoad()
    {
        await storage.Write("views.json", """{"user":{"Default":{"IncludedCustomTags":[2],"ExcludedCustomTags":[],"IncludedTraits":4}}}""");

        SavedViews saved = await store.Load("user", TestContext.Current.CancellationToken);

        Assert.Equal(GameTraits.CoOp, saved.Default.IncludedTraits);
    }

    [Fact]
    public async Task SavingReplacesAnAccountsViews()
    {
        await store.Save("user", new() { Named = [new() { Name = "Gone", Filters = new() }] }, TestContext.Current.CancellationToken);

        await store.Save("user", new(), TestContext.Current.CancellationToken);

        Assert.Empty((await store.Load("user", TestContext.Current.CancellationToken)).Named);
    }

    [Fact]
    public async Task NothingSavedLoadsAsOnlyADefaultViewFilteringByNothing()
    {
        SavedViews views = await store.Load("user", TestContext.Current.CancellationToken);

        Assert.True(views.Default.IsEmpty);
        Assert.Empty(views.Named);
    }

    [Theory]
    [InlineData("not json")]
    [InlineData("")]
    [InlineData("null")]
    [InlineData("""{"user":null}""")]
    [InlineData("""{"user":{"Default":null}}""")]
    [InlineData("""{"user":{"Named":null}}""")]
    [InlineData("""{"user":{"Named":[null]}}""")]
    [InlineData("""{"user":{"Named":[{"Name":"a"}]}}""")]
    [InlineData("""{"user":{"Named":[{"Filters":{}}]}}""")]
    [InlineData("""{"user":{"Named":[{"Name":null,"Filters":{}}]}}""")]
    [InlineData("""{"user":{"Named":[{"Name":"a","Filters":null}]}}""")]
    [InlineData("""{"user":{"Named":[{"Name":"a","Filters":{"Price":null}}]}}""")]
    [InlineData("""{"user":{"Default":{"IncludedTags":null}}}""")]
    [InlineData("""{"user":{"Default":{"Appraisals":null}}}""")]
    [InlineData("""{"user":{"Default":{"Rating":null}}}""")]
    [InlineData("""{"user":{"Default":{"ReviewCount":null}}}""")]
    [InlineData("""{"user":{"Default":{"Release":null}}}""")]
    [InlineData("""{"user":{"Default":{"ExcludedTags":[null]}}}""")]
    [InlineData("""{"user":{"Default":{"IncludedTags":[{"Id":1,"Name":null}]}}}""")]
    [InlineData("""{"user":{"Default":{"IncludedTags":[{"Id":1}]}}}""")]
    public async Task ADamagedEarlierFileIsReportedAndNeverWrittenOver(string content)
    {
        await storage.Write("views.json", content);

        await Assert.ThrowsAsync<InvalidDataException>(() => store.Load("user", TestContext.Current.CancellationToken));
        await Assert.ThrowsAsync<InvalidDataException>(() => store.Save("user", new(), TestContext.Current.CancellationToken));

        Assert.Equal(content, await storage.Read("views.json"));
    }

    [Theory]
    [InlineData("not json")]
    [InlineData("""{"user":null}""")]
    [InlineData("""{"user":{"Price":null}}""")]
    public async Task ADamagedFileOfEarlierDefaultsIsReported(string content)
    {
        await storage.Write("defaults.json", content);

        InvalidDataException exception = await Assert.ThrowsAsync<InvalidDataException>(() => store.Load("user", TestContext.Current.CancellationToken));

        Assert.Contains("defaults.json", exception.Message);
    }

    [Fact]
    public async Task EarlierViewsAreBroughtInOnceAndTheirFileKept()
    {
        string earlier = """{"user":{"Default":{},"Named":[{"Name":"Backlog","Filters":{"IncludedTraits":4}}]}}""";
        await storage.Write("views.json", earlier);

        Assert.Equal("Backlog", (await store.Load("User", TestContext.Current.CancellationToken)).Named.Single().Name);
        await store.Save("user", new(), TestContext.Current.CancellationToken);

        Assert.Empty((await Create().Load("user", TestContext.Current.CancellationToken)).Named);
        Assert.Equal(earlier, await storage.Read("views.json"));
    }

    public void Dispose()
        => storage.Dispose();

    private ViewStore Create()
        => new(storage.Databases(), storage.Earlier());
}
