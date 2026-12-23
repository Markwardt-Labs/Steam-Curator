namespace Markwardt.SteamCurator.Tests;

public sealed class DescriptorSurveyTests
{
    private readonly TestDescribing test = new();
    private readonly DescriptorSurvey survey = new();

    [Fact]
    public void CountsTheGamesEachContentDescriptorIsASignificantPartOf()
    {
        DescriptorTree tree = test.Tree("Gore", "Flaying", "Unchecked").Apply(
        [
            new() { Kind = TreeChangeKind.Link, Id = 2, Broader = "Gore" },
            test.Add("Tedious") with { DescriptorKind = DescriptorKind.Judgment }
        ]).Tree;
        GameDescription[] games =
        [
            Described(1, (2, DescriptorLevel.Core), (4, DescriptorLevel.Core)),
            Described(2, (2, DescriptorLevel.Prominent)),
            Described(3, (2, DescriptorLevel.Incidental)),
            Described(4, (1, DescriptorLevel.Core), (2, DescriptorLevel.Absent))
        ];

        IReadOnlyDictionary<int, DescriptorUsage> usage = survey.Count(tree, games, new Dictionary<uint, bool> { [1] = true, [2] = false, [3] = true });

        Assert.Equal([1, 2], usage.Keys.Order());
        Assert.Equal(new() { Fits = 3, Checked = 4, Wanted = 1, Unwanted = 1 }, usage[1]);
        Assert.Equal(new() { Fits = 2, Checked = 4, Wanted = 1, Unwanted = 1 }, usage[2]);
    }

    [Fact]
    public void FindsDescriptorsOnNearlyTheSameGamesButNotOneAndAFinerKindOfIt()
    {
        DescriptorTree tree = test.Tree("Gore", "Blood", "Traps", "Flaying").Apply([new() { Kind = TreeChangeKind.Link, Id = 4, Broader = "Gore" }]).Tree;
        List<GameDescription> games = Enumerable.Range(1, 5)
            .Select(x => Described((uint)x, (1, DescriptorLevel.Core), (2, DescriptorLevel.Core), (3, x == 1 ? DescriptorLevel.Core : DescriptorLevel.Absent), (4, DescriptorLevel.Core)))
            .ToList();

        Assert.Equal([(1, 2), (2, 4)], survey.Overlaps(tree, games).Order());
    }

    [Theory]
    [InlineData(3, false)]
    [InlineData(4, true)]
    public void TooFewGamesDoNotSayTwoMeanTheSame(int games, bool expected)
    {
        HashSet<uint> found = Enumerable.Range(1, games).Select(x => (uint)x).ToHashSet();

        Assert.Equal(expected, survey.IsAlike(found, found));
    }

    private GameDescription Described(uint appId, params (int Id, DescriptorLevel Level)[] ratings)
        => new() { AppId = appId, Ratings = ratings.ToDictionary(x => x.Id, x => new DescriptorRating(x.Level, 1)) };
}
