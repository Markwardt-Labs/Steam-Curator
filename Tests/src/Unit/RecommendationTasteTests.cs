namespace Markwardt.SteamCurator.Tests;

public sealed class RecommendationTasteTests
{
    private readonly RecommendationTaste taste = new();
    private int changes;

    public RecommendationTasteTests()
    {
        taste.SetTags([new() { Id = 1, Name = "Action" }, new() { Id = 2, Name = "Puzzle" }, new() { Id = 3, Name = "Action Puzzle" }, new() { Id = 4, Name = "Horror" }]);
        taste.Changed += () => changes++;
    }

    [Fact]
    public void StartWithNothingPinnedOrLearned()
    {
        Assert.False(taste.HasPinned);
        Assert.False(taste.HasLearned);
        Assert.Equal("Learned", taste.Summary);
        Assert.Empty(taste.Pins);
        Assert.Empty(taste.Liked);
        Assert.Empty(taste.Disliked);
        Assert.Empty(taste.Pinned);
        Assert.Empty(taste.Matches);
    }

    [Fact]
    public void TagsAreFoundByNameWithThoseStartingWithTheTextFirst()
    {
        taste.Search = "puzzle";
        Assert.Equal(["Puzzle", "Action Puzzle"], taste.Matches.Select(x => x.Name));

        taste.Search = "  ";
        Assert.Empty(taste.Matches);

        taste.Search = "zzz";
        Assert.Empty(taste.Matches);
    }

    [Fact]
    public void ATagIsPinnedAsLikedOrDislikedAndSaysSo()
    {
        taste.Search = "horror";
        ITasteMatch match = Assert.Single(taste.Matches);

        match.LikeCommand.Execute(null);

        Assert.Equal(1, changes);
        Assert.Equal(new Dictionary<int, bool> { [4] = true }, taste.Pins);
        Assert.Equal("1 Liked", taste.Summary);
        Assert.True(taste.HasPinned);
        Assert.Equal(["Horror"], taste.Pinned.Select(x => x.Name));
        Assert.True(taste.Pinned[0].IsPinned);
        match = Assert.Single(taste.Matches);
        Assert.True(match.IsLiked);
        Assert.False(match.IsDisliked);
        Assert.False(match.LikeCommand.CanExecute(null));

        match.DislikeCommand.Execute(null);

        Assert.Equal(2, changes);
        Assert.Equal(new Dictionary<int, bool> { [4] = false }, taste.Pins);
        Assert.Equal("1 Disliked", taste.Summary);
        Assert.True(Assert.Single(taste.Matches).IsDisliked);
    }

    [Fact]
    public void ThePinsAreCountedByKindAndListedByName()
    {
        taste.Search = "action";
        taste.Matches[0].LikeCommand.Execute(null);
        taste.Matches[1].LikeCommand.Execute(null);
        taste.Search = "horror";
        taste.Matches[0].DislikeCommand.Execute(null);

        Assert.Equal("2 Liked, 1 Disliked", taste.Summary);
        Assert.Equal(["Action", "Action Puzzle", "Horror"], taste.Pinned.Select(x => x.Name));
    }

    [Fact]
    public void APinnedTagIsForgottenWithItsButton()
    {
        taste.Search = "horror";
        taste.Matches[0].LikeCommand.Execute(null);

        taste.Pinned[0].ForgetCommand.Execute(null);

        Assert.Equal(2, changes);
        Assert.False(taste.HasPinned);
        Assert.Empty(taste.Pins);
        Assert.Equal("Learned", taste.Summary);
        Assert.False(Assert.Single(taste.Matches).IsLiked);
    }

    [Fact]
    public void ResetCommandUnpinsEverythingAndSaysSoButResetDoesNot()
    {
        taste.Search = "puzzle";
        taste.Matches[0].LikeCommand.Execute(null);
        taste.Matches[1].DislikeCommand.Execute(null);
        taste.Learn([new() { TagId = 1, Weight = 0.2 }], []);

        taste.ResetCommand.Execute(null);

        Assert.Equal(3, changes);
        Assert.Empty(taste.Pins);
        Assert.True(taste.HasLearned);

        taste.Matches[0].LikeCommand.Execute(null);
        taste.Reset();

        Assert.Equal(4, changes);
        Assert.Empty(taste.Pins);
        Assert.False(taste.HasLearned);
        Assert.Equal(string.Empty, taste.Search);
        Assert.Empty(taste.Matches);
    }

    [Fact]
    public void WhatTheGamesLeanTowardIsListedWithAReasonAndLeavesOutUnnamedTags()
    {
        taste.Learn(
            [new() { TagId = 1, Weight = 0.25 }, new() { TagId = 2, Weight = 0.3, IsPinned = true }, new() { TagId = 99, Weight = 0.5 }],
            [new() { TagId = 4, Weight = -0.1 }, new() { TagId = 3, Weight = -0.3, IsPinned = true }]);

        Assert.True(taste.HasLearned);
        Assert.Equal(["Action", "Puzzle"], taste.Liked.Select(x => x.Name));
        Assert.Equal(["Horror", "Action Puzzle"], taste.Disliked.Select(x => x.Name));
        Assert.Equal("Your games lean toward it (+0.25)", taste.Liked[0].Description);
        Assert.Equal("Your games lean away from it (-0.10)", taste.Disliked[0].Description);
        Assert.Equal("Pinned as liked", taste.Liked[1].Description);
        Assert.Equal("Pinned as disliked", taste.Disliked[1].Description);
        Assert.False(taste.Liked[0].IsPinned);
        Assert.True(taste.Liked[1].IsPinned);
        Assert.Equal(0, changes);
    }

    [Fact]
    public void ListedTagsGetNamesWhenTheTagsArriveAfterwards()
    {
        RecommendationTaste late = new();
        late.Learn([new() { TagId = 1, Weight = 0.2 }], []);
        Assert.False(late.HasLearned);

        late.SetTags([new() { Id = 1, Name = "Action" }]);

        Assert.Equal(["Action"], late.Liked.Select(x => x.Name));
    }

    [Fact]
    public void ChangesAreReportedToThoseWatchingTheProperties()
    {
        List<string?> raised = [];
        taste.PropertyChanged += (_, e) => raised.Add(e.PropertyName);
        taste.Search = "horror";
        raised.Clear();

        taste.Matches[0].LikeCommand.Execute(null);

        Assert.Contains(nameof(IRecommendationTaste.HasPinned), raised);
        Assert.Contains(nameof(IRecommendationTaste.Summary), raised);
        Assert.Contains(nameof(IRecommendationTaste.Pinned), raised);
        Assert.Contains(nameof(IRecommendationTaste.Matches), raised);
    }
}
