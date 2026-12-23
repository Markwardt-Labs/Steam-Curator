namespace Markwardt.SteamCurator.Tests;

public sealed class SeedSetupTests
{
    [Fact]
    public void NeitherTheOrderThingsWereChosenInNorTheirNamesMakeADifference()
    {
        SeedSetup setup = new()
        {
            Filters = new() { IncludedTags = [Tag(1, "Action"), Tag(2, "Puzzle")] },
            Groups = [new() { Added = [Game(5, "Five"), Game(6, "Six")] }],
            Removed = [Game(7, "Seven"), Game(8, "Eight")]
        };
        SeedSetup same = new()
        {
            Filters = new() { IncludedTags = [Tag(2, "Puzzles"), Tag(1, "Action")] },
            Groups = [new() { Added = [Game(6, "Six"), Game(5, "Renamed")] }],
            Removed = [Game(8, "Eight"), Game(7, "Seven")]
        };

        Assert.True(setup.Matches(same));
        Assert.False(setup.Matches(same with { Groups = [new() { Added = same.Groups[0].Added, Draws = 4 }] }));
        Assert.False(setup.Matches(same with { Removed = [Game(7, "Seven")] }));
        Assert.False(setup.Matches(same with { Filters = same.Filters with { Price = new() { Maximum = 10 } } }));
    }

    [Fact]
    public void DamagedDataIsNotWhole()
    {
        Assert.True(new SavedSeeds { Named = [new() { Name = "Mine", Setup = new() }] }.IsWhole);
        Assert.False(new SavedSeeds { Named = [new() { Name = null!, Setup = new() }] }.IsWhole);
        Assert.False(new SavedSeeds { Named = [new() { Name = "Mine", Setup = new() { Groups = [] } }] }.IsWhole);
        Assert.False(new SavedSeeds { Named = [new() { Name = "Mine", Setup = new() { Filters = new() { Rating = null! } } }] }.IsWhole);
    }

    private StoreTag Tag(int id, string name)
        => new() { Id = id, Name = name };

    private NamedGame Game(uint appId, string name)
        => new() { AppId = appId, Name = name };
}
