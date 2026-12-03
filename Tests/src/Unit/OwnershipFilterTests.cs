namespace Markwardt.SteamCurator.Tests;

public sealed class OwnershipFilterTests
{
    private readonly OwnershipFilter filter = new();

    [Fact]
    public void OffersEveryKind()
    {
        Assert.Equal(["Owned", "Shared", "Wishlisted"], filter.Choices.Select(x => x.Name));
        Assert.True(filter.Matches(GameOwnership.None));
        Assert.Empty(filter.Summary);
    }

    [Fact]
    public void MatchesAnyIncludedKindAndNoExcludedOne()
    {
        filter.Choose(GameOwnership.Owned | GameOwnership.Shared, GameOwnership.Wishlisted);

        Assert.True(filter.Matches(GameOwnership.Owned));
        Assert.True(filter.Matches(GameOwnership.Shared));
        Assert.False(filter.Matches(GameOwnership.Shared | GameOwnership.Wishlisted));
        Assert.False(filter.Matches(GameOwnership.None));
        Assert.Equal(3, filter.ChosenCount);
        Assert.Equal("Owned, Shared, no Wishlisted", filter.Summary);
    }

    [Fact]
    public void ASnapshotIsLeftAloneByLaterChoices()
    {
        filter.Choose(GameOwnership.Owned, GameOwnership.None);
        Func<GameOwnership, bool> passes = filter.Snapshot();

        filter.Reset();

        Assert.False(passes(GameOwnership.Shared));
        Assert.True(filter.Matches(GameOwnership.Shared));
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
