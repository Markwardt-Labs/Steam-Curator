namespace Markwardt.SteamCurator.Tests;

public sealed class SeedStoreTests : IDisposable
{
    private readonly TestStorage storage = new();

    [Fact]
    public async Task KeepsSeedsForEachAccountBetweenRuns()
    {
        SeedSetup setup = new()
        {
            Filters = new() { ExcludedTags = [new() { Id = 3, Name = "Horror" }], ExcludedTraits = GameTraits.Adult, Price = new() { Maximum = 9.99m } },
            Groups =
            [
                new()
                {
                    Added = [new() { AppId = 5, Name = "Five" }],
                    Draws = 2,
                    Favored = [new() { Id = 7, Name = "Gore" }],
                    Rejected = [new() { AppId = 8, Name = "Eight" }],
                    Filters = new() { IncludedDescriptors = [new() { Id = 7, Name = "Gore" }] }
                },
                new() { Draws = 0, Filters = new() { Release = new() { Period = ReleasePeriod.ThisYear } } }
            ],
            Removed = [new() { AppId = 6, Name = "Six" }]
        };
        await Create().Save("user", new() { Start = "Mine", Named = [new() { Name = "Mine", Setup = setup }] }, TestContext.Current.CancellationToken);

        SavedSeeds saved = await Create().Load("USER", TestContext.Current.CancellationToken);

        Assert.Equal("Mine", saved.Start);
        SavedSeed named = Assert.Single(saved.Named);
        Assert.Equal("Mine", named.Name);
        Assert.True(named.Setup.Matches(setup));
        Assert.Equal("Five", named.Setup.Groups[0].Added.Single().Name);
        Assert.Equal("Gore", named.Setup.Groups[0].Favored.Single().Name);
        Assert.Equal("Eight", named.Setup.Groups[0].Rejected.Single().Name);
        Assert.Equal("Gore", named.Setup.Groups[0].Filters.IncludedDescriptors.Single().Name);
        Assert.Empty((await Create().Load("other", TestContext.Current.CancellationToken)).Named);
    }

    [Fact]
    public async Task NothingSavedLoadsAsNoSeeds()
    {
        SavedSeeds saved = await Create().Load("user", TestContext.Current.CancellationToken);

        Assert.Empty(saved.Named);
        Assert.Null(saved.Start);
    }

    public void Dispose()
        => storage.Dispose();

    private SeedStore Create()
        => new(storage.Databases());
}
