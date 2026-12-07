namespace Markwardt.SteamCurator.Tests;

public sealed class OwnershipFilterTests
{
    private readonly OwnershipFilter filter = new();

    [Fact]
    public void OffersEveryKind()
    {
        Assert.Equal(["Owned", "Shared", "Installed", "Unreleased", "Priority", "Tracked", "Backburner", "Dismissed"], filter.Choices.Select(x => x.Name));
        Assert.True(filter.Matches(GameOwnership.None));
        Assert.Empty(filter.Summary);
    }

    [Fact]
    public void SplitsItsChoicesIntoStatusAndTrackingLevels()
    {
        Assert.Equal(["Owned", "Shared", "Installed", "Unreleased"], filter.StatusChoices.Select(x => x.Name));
        Assert.Equal(["Priority", "Tracked", "Backburner", "Dismissed"], filter.TrackingChoices.Select(x => x.Name));
    }

    [Fact]
    public void MatchesAnyIncludedKindAndNoExcludedOne()
    {
        filter.Choose(GameOwnership.Owned | GameOwnership.Shared, GameOwnership.Backburner);

        Assert.True(filter.Matches(GameOwnership.Owned));
        Assert.True(filter.Matches(GameOwnership.Shared));
        Assert.False(filter.Matches(GameOwnership.Shared | GameOwnership.Backburner));
        Assert.False(filter.Matches(GameOwnership.None));
        Assert.Equal(3, filter.ChosenCount);
        Assert.Equal("Owned, Shared, No Backburner", filter.Summary);
        Assert.Equal("Owned, Shared", filter.StatusSummary);
        Assert.Equal("No Backburner", filter.TrackingSummary);
    }

    [Fact]
    public void IncludingUnreleasedNarrowsWhatIsIncludedInsteadOfWideningIt()
    {
        filter.Choose(GameOwnership.Unreleased, GameOwnership.None);
        Assert.True(filter.Matches(GameOwnership.Unreleased));
        Assert.True(filter.Matches(GameOwnership.Owned | GameOwnership.Unreleased));
        Assert.False(filter.Matches(GameOwnership.Owned));
        Assert.False(filter.Matches(GameOwnership.None));

        filter.Choose(GameOwnership.Unreleased | GameOwnership.Owned | GameOwnership.Shared, GameOwnership.None);
        Assert.True(filter.Matches(GameOwnership.Owned | GameOwnership.Unreleased));
        Assert.True(filter.Matches(GameOwnership.Shared | GameOwnership.Unreleased));
        Assert.False(filter.Matches(GameOwnership.Owned));
        Assert.False(filter.Matches(GameOwnership.Unreleased));

        filter.Choose(GameOwnership.None, GameOwnership.Unreleased);
        Assert.False(filter.Matches(GameOwnership.Unreleased | GameOwnership.Owned));
        Assert.True(filter.Matches(GameOwnership.Owned));
        Assert.True(filter.Matches(GameOwnership.None));
    }

    [Fact]
    public void OnlyTheUsersChoicesAreAnnounced()
    {
        int changes = 0;
        filter.Changed += () => changes++;

        filter.Choose(GameOwnership.Owned, GameOwnership.Owned);
        filter.Reset();
        Assert.Equal(0, changes);
        filter.Choose(GameOwnership.Owned, GameOwnership.Owned);
        Assert.Equal(GameOwnership.None, filter.Included);
        Assert.Equal(GameOwnership.Owned, filter.Excluded);

        filter.Choices[0].IncludeCommand.Execute(null);

        Assert.Equal(1, changes);
        Assert.Equal(GameOwnership.Owned, filter.Included);
        Assert.Equal(GameOwnership.None, filter.Excluded);
    }
}
