namespace Markwardt.SteamCurator.Tests;

public sealed class DescriptorTreeTests
{
    private readonly TestDescribing test = new();

    [Fact]
    public void AddingNumbersDescriptorsAndSkipsNamesAlreadyThere()
    {
        (DescriptorTree tree, IReadOnlyList<TreeChange> made) = new DescriptorTree().Apply(
            [test.Add("Gore"), test.Add("gore"), test.Add("Puzzles") with { Category = " / " }, test.Add("Empty") with { Definition = " " }]);

        Assert.Equal([1, 2], tree.Descriptors.Select(x => x.Id));
        Assert.Equal(["Things", "Other"], tree.Descriptors.Select(x => x.Category));
        Assert.Equal([1, 2], made.Select(x => x.Id));
        Assert.Equal(3, tree.NextId);
        Assert.Equal(1, tree.Version);
    }

    [Fact]
    public void OnlyRedefiningMakesADescriptorNewToGames()
    {
        DescriptorTree tree = test.Tree("Gore", "Puzzles", "Riddles");

        (DescriptorTree revised, IReadOnlyList<TreeChange> made) = tree.Apply(
        [
            new() { Kind = TreeChangeKind.Redefine, Id = 1, Definition = "Has a lot of blood." },
            new() { Kind = TreeChangeKind.Rename, Id = 2, Name = "Puzzle solving" },
            new() { Kind = TreeChangeKind.Move, Id = 2, Category = "Mechanics/Thinking" },
            new() { Kind = TreeChangeKind.Merge, Id = 3, IntoId = 2 },
            new() { Kind = TreeChangeKind.Remove, Id = 42 },
            new() { Kind = TreeChangeKind.Rename, Id = 1, Name = "puzzle solving" }
        ]);

        Assert.Equal(4, made.Count);
        Assert.Equal(["Gore", "Puzzle solving"], revised.Descriptors.Select(x => x.Name));
        Assert.Equal([2, 1], revised.Descriptors.Select(x => x.Revision));
        Assert.Equal("Mechanics/Thinking", revised.Find(2)!.Category);
    }

    [Fact]
    public void ChangingNothingLeavesTheTreeAsItWas()
    {
        DescriptorTree tree = test.Tree("Gore");

        Assert.Same(tree, tree.Apply([new() { Kind = TreeChangeKind.Remove, Id = 9 }]).Tree);
    }
}
