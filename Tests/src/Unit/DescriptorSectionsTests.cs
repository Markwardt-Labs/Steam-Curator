namespace Markwardt.SteamCurator.Tests;

public sealed class DescriptorSectionsTests
{
    private readonly TagFilter filter = new();
    private readonly DescriptorSections sections;

    public DescriptorSectionsTests()
    {
        sections = new(filter);
        filter.SetTags(new[] { "Ants", "Bats", "Cats", "Dogs", "Eels" }.Select((name, i) => new StoreTag { Id = i + 1, Name = name }).ToList());
    }

    [Fact]
    public void SplitsByWhetherLikedWithTheStrongestFirst()
    {
        Assert.Equal(["Ants", "Bats", "Cats", "Dogs", "Eels"], Names(sections.Neutral));

        sections.Rank(new Dictionary<int, int> { [1] = 8, [2] = -8, [3] = 50, [4] = -67 });

        Assert.Equal(["Cats", "Ants"], Names(sections.Positive));
        Assert.Equal(["Dogs", "Bats"], Names(sections.Negative));
        Assert.Equal(["Eels"], Names(sections.Neutral));
    }

    [Fact]
    public void TheChosenStayOnTopOfTheirSectionWhateverIsSearchedFor()
    {
        sections.Rank(new Dictionary<int, int> { [1] = 8, [3] = 50 });

        sections.Positive.Choices.Single(x => x.Name == "Ants").IncludeCommand.Execute(null);

        Assert.Equal(["Ants", "Cats"], Names(sections.Positive));
        Assert.Equal("Ants", sections.Positive.Summary);
        Assert.Empty(sections.Negative.Summary);
        Assert.Empty(sections.Neutral.Summary);

        sections.Positive.Search = "zzz";
        sections.Neutral.Search = "do";

        Assert.Equal(["Ants"], Names(sections.Positive));
        Assert.Equal(["Dogs"], Names(sections.Neutral));

        filter.Reset();

        Assert.Empty(sections.Positive.Search);
        Assert.Empty(sections.Neutral.Search);
        Assert.Empty(sections.Positive.Summary);
        Assert.Equal(["Cats", "Ants"], Names(sections.Positive));
    }

    [Fact]
    public void RankingByTheSameScoresLeavesTheListsAsTheyWere()
    {
        sections.Rank(new Dictionary<int, int> { [1] = 8 });
        IReadOnlyList<ITagChoice> listed = sections.Positive.Choices;

        sections.Rank(new Dictionary<int, int> { [1] = 8 });

        Assert.Same(listed, sections.Positive.Choices);
    }

    private IEnumerable<string> Names(IDescriptorSection section)
        => section.Choices.Select(x => x.Name);
}
