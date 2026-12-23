namespace Markwardt.SteamCurator.Tests;

public sealed class DescriptorLinkTests
{
    private readonly TestDescribing test = new();
    private readonly DescriptorMeasure measure = new();

    [Fact]
    public void ADescriptorCanBeAddedUnderOneAddedAfterIt()
    {
        DescriptorTree tree = new DescriptorTree().Apply([test.Add("Flaying") with { Broader = "gore" }, test.Add("Gore")]).Tree;

        Assert.Equal((2, 0), (tree.Find(1)!.Broader, tree.Find(2)!.Broader));
    }

    [Fact]
    public void LinksAreMadeAndUnmadeWithoutCheckingGamesAgain()
    {
        DescriptorTree tree = test.Tree("Gore", "Flaying");

        (DescriptorTree linked, IReadOnlyList<TreeChange> made) = tree.Apply([Link(2, "Gore")]);

        Assert.Equal((1, 1, tree.Version + 1), (linked.Find(2)!.Broader, linked.Find(2)!.Revision, linked.Version));
        Assert.Single(made);
        Assert.Empty(linked.Apply([Link(2, "Gore")]).Made);
        Assert.Equal(0, linked.Apply([Link(2, string.Empty)]).Tree.Find(2)!.Broader);
    }

    [Theory]
    [InlineData(1, "Flaying")]
    [InlineData(1, "Gore")]
    [InlineData(1, "Tedious")]
    [InlineData(1, "Nothing")]
    [InlineData(9, "Gore")]
    public void ALinkBackToItselfToAnotherKindOrToNothingIsNotMade(int id, string broader)
    {
        DescriptorTree tree = test.Tree("Gore").Apply(
        [
            test.Add("Flaying") with { Broader = "Gore" },
            test.Add("Tedious") with { DescriptorKind = DescriptorKind.Judgment }
        ]).Tree;

        Assert.Empty(tree.Apply([Link(id, broader)]).Made);
    }

    [Theory]
    [InlineData(0, 1)]
    [InlineData(4, 4)]
    public void WhatWasUnderOneTakenOutGoesToWhatItIsFoldedIntoOrElseUpALevel(int into, int expected)
    {
        TreeChangeKind kind = into == 0 ? TreeChangeKind.Remove : TreeChangeKind.Merge;

        // Gore, then Flaying under it, then Skinning under that, with Torture beside them.
        DescriptorTree tree = test.Tree("Gore").Apply([test.Add("Flaying") with { Broader = "Gore" }, test.Add("Skinning") with { Broader = "Flaying" }, test.Add("Torture")]).Tree;

        DescriptorTree after = tree.Apply([new() { Kind = kind, Id = 2, IntoId = into }]).Tree;

        Assert.Equal(expected, after.Find(3)!.Broader);
    }

    [Fact]
    public void FoldingIntoWhatWasUnderItLeavesNoLoop()
    {
        DescriptorTree tree = test.Tree("Gore").Apply([test.Add("Flaying") with { Broader = "Gore" }, test.Add("Skinning") with { Broader = "Flaying" }]).Tree;

        DescriptorTree after = tree.Apply([new() { Kind = TreeChangeKind.Merge, Id = 1, IntoId = 3 }]).Tree;

        Assert.Equal((0, 2), (after.Find(2)!.Broader, after.Find(3)!.Broader));
    }

    [Fact]
    public void AGameWithAFinerKindHasTheBroaderOnes()
    {
        DescriptorTree tree = test.Tree("Gore").Apply([test.Add("Flaying") with { Broader = "Gore" }, test.Add("Skinning") with { Broader = "Flaying" }, test.Add("Traps")]).Tree;
        Dictionary<int, Descriptor> known = tree.Descriptors.ToDictionary(x => x.Id);
        GameDescription game = Described(1, (1, DescriptorLevel.Incidental), (3, DescriptorLevel.Core));

        Assert.Equal(new Dictionary<int, double> { [1] = 1, [2] = 1, [3] = 1 }, measure.Has(game, known));
        Assert.Equal([1, 2, 3], tree.Present(game).Order());
        Assert.Equal([4], tree.Present(Described(2, (4, DescriptorLevel.Core))));
    }

    [Fact]
    public void ABroaderOneAddedLaterIsAsCommonAsItsFinerKindsShow()
    {
        DescriptorTree tree = test.Tree("Gore").Apply([test.Add("Flaying") with { Broader = "Gore" }]).Tree;
        Dictionary<int, Descriptor> known = tree.Descriptors.ToDictionary(x => x.Id);

        // Neither game was checked for the broader one itself.
        Dictionary<int, double> rarity = measure.Rarity([Described(1, (2, DescriptorLevel.Core)), Described(2, (2, DescriptorLevel.Absent))], known);

        Assert.Equal(rarity[2], rarity[1]);
    }

    [Fact]
    public void DifferentKindsOfOneThingAreStillAlikeWhenLinked()
    {
        DescriptorTree apart = test.Tree("Gore", "Flaying", "Burning");
        DescriptorTree linked = apart.Apply([Link(2, "Gore"), Link(3, "Gore")]).Tree;
        GameDescription flaying = Described(1, (2, DescriptorLevel.Core));
        GameDescription burning = Described(2, (3, DescriptorLevel.Core));

        Assert.Equal(0, Likeness(apart));
        Assert.True(Likeness(linked) > 0);

        double Likeness(DescriptorTree tree)
        {
            Dictionary<int, Descriptor> known = tree.Descriptors.ToDictionary(x => x.Id);
            return measure.Likeness(measure.Has(flaying, known), measure.Has(burning, known), new Dictionary<int, double>());
        }
    }

    [Fact]
    public void WhatIsDislikedByHandIsNotSoughtInAnyFinerKindOfIt()
    {
        DescriptorTree tree = test.Tree("Gore").Apply([test.Add("Flaying") with { Broader = "Gore" }, test.Add("Traps")]).Tree;
        Dictionary<uint, GameDescription> descriptions = new[]
        {
            Described(1, (2, DescriptorLevel.Core), (3, DescriptorLevel.Core)),
            Described(2, (2, DescriptorLevel.Core), (3, DescriptorLevel.Absent)),
            Described(3, (2, DescriptorLevel.Absent), (3, DescriptorLevel.Core))
        }.ToDictionary(x => x.AppId);
        RankingInput input = new()
        {
            Tree = tree,
            Descriptions = descriptions,
            Candidates = [new(2, 1, 1), new(3, 1, 1)],
            Seeds = [1]
        };
        DescriptorRanker ranker = new();

        IReadOnlyDictionary<uint, double> sought = ranker.Score(input);
        IReadOnlyDictionary<uint, double> disliked = ranker.Score(input with { SetScores = new Dictionary<int, int> { [1] = -100 } });

        Assert.True(sought[2] / sought[3] > disliked[2] / disliked[3]);
        Assert.True(disliked[3] > disliked[2]);
    }

    private TreeChange Link(int id, string broader)
        => new() { Kind = TreeChangeKind.Link, Id = id, Broader = broader };

    private GameDescription Described(uint appId, params (int Id, DescriptorLevel Level)[] ratings)
        => new() { AppId = appId, Ratings = ratings.ToDictionary(x => x.Id, x => new DescriptorRating(x.Level, 1)) };
}
