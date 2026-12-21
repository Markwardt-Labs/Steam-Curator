namespace Markwardt.SteamCurator.Tests;

public sealed class TasteProfileTests
{
    [Fact]
    public void GamesWithTagsOfLikedGamesAreLikedMoreThanOthers()
    {
        TasteProfile profile = new([Entry(1, Appraisal.Favorite, 10, 11), Entry(2, Appraisal.Love, 10, 12), Entry(3, Appraisal.Hate, 20, 21)], []);

        Assert.True(profile.Affinity([10, 11]) > profile.Affinity([10, 30]));
        Assert.True(profile.Affinity([10, 30]) > profile.Affinity([30, 31]));
        Assert.Equal(0, profile.Affinity([30, 31]));
        Assert.Equal(0, profile.Affinity([20, 21]));
        Assert.InRange(profile.Affinity([10, 11, 12]), 0, 1);
    }

    [Fact]
    public void DislikedAndDismissedGamesMakeTheTagsTheyHaveUnwelcome()
    {
        TasteProfile profile = new([Entry(1, Appraisal.Favorite, 10), Entry(2, Appraisal.Dislike, 20)], [Entry(3, null, 30)]);

        Assert.True(profile.Aversion([20]) > 0);
        Assert.True(profile.Aversion([30]) > 0);
        Assert.True(profile.Aversion([20]) > profile.Aversion([30, 31]));
        Assert.Equal(0, profile.Aversion([10]));
        Assert.Equal(0, profile.Aversion([99]));
    }

    [Fact]
    public void HatingCountsForMoreThanDislikingAndDismissingForLess()
    {
        TasteProfile profile = new([Entry(4, Appraisal.Love, 10), Entry(1, Appraisal.Hate, 20, 40), Entry(2, Appraisal.Dislike, 21, 40)], [Entry(3, null, 22, 40)]);

        Assert.True(profile.Aversion([20]) > profile.Aversion([21]));
        Assert.True(profile.Aversion([21]) > profile.Aversion([22]));
    }

    [Fact]
    public void WithoutAnyGamesNothingIsLikedOrDisliked()
    {
        TasteProfile profile = new([], []);

        Assert.Equal(0, profile.Affinity([1, 2]));
        Assert.Equal(0, profile.Aversion([1, 2]));
        Assert.Empty(profile.Favorites(4));
    }

    [Fact]
    public void GamesWithoutTagsOrInformationAreLeftOut()
    {
        GameEntry bare = new(5, Mock.Of<IGameActions>()) { Appraisal = Appraisal.Love };
        TasteProfile profile = new([bare, Entry(1, Appraisal.Love, 10), Entry(3, Appraisal.Like, 30)], []);

        Assert.Equal([], profile.Favorites(4));
        Assert.True(profile.Affinity([10]) > 0);
    }

    [Fact]
    public void LikenessIsHowAlikeTwoGamesTagsAre()
    {
        TasteProfile profile = new([Entry(1, Appraisal.Love, 1, 2, 3)], []);

        Assert.Equal(1, profile.Likeness([1, 2, 3], [1, 2, 3]), 6);
        Assert.Equal(0, profile.Likeness([1, 2], [3, 4]));
        Assert.Equal(0, profile.Likeness([], [3, 4]));
        Assert.InRange(profile.Likeness([1, 2], [2, 3]), 0.1, 0.9);
        Assert.True(profile.Likeness([1, 2, 3], [1, 2, 4]) > profile.Likeness([1, 2, 3], [1, 4, 5]));
    }

    [Fact]
    public void FavoriteTagsAreThoseSeveralLikedGamesHaveMostTellingFirst()
    {
        TasteProfile profile = new(
            [
                Entry(1, Appraisal.Favorite, 10, 11, 1),
                Entry(2, Appraisal.Favorite, 10, 11, 1),
                Entry(3, Appraisal.Like, 10, 12, 1),
                Entry(4, Appraisal.Like, 13, 1),
                Entry(5, Appraisal.Hate, 14, 14, 1)
            ],
            []);

        IReadOnlyList<int> favorites = profile.Favorites(4);

        Assert.Equal(10, favorites[0]);
        Assert.Contains(11, favorites);
        Assert.DoesNotContain(12, favorites);
        Assert.DoesNotContain(13, favorites);
        Assert.DoesNotContain(14, favorites);
        Assert.Equal(2, profile.Favorites(2).Count);
    }

    [Fact]
    public void APriorityLeansTheProfileAsALoveDoesAndATrackedGameAsALike()
    {
        TasteProfile appraised = new([Entry(1, Appraisal.Love, 10), Entry(2, Appraisal.Like, 20)], []);
        TasteProfile tracked = new([], [], [Tracked(1, Tracking.Priority, 10), Tracked(2, Tracking.Tracked, 20)]);

        Assert.Equal(appraised.Affinity([10]), tracked.Affinity([10]), 10);
        Assert.Equal(appraised.Aversion([20]), tracked.Aversion([20]), 10);
        Assert.True(tracked.Affinity([10]) > 0);
        Assert.True(tracked.Aversion([20]) > 0);
    }

    [Fact]
    public void ABackburnerGameOnlyLeansTheProfileALittle()
    {
        TasteProfile profile = new([Entry(1, Appraisal.Love, 10), Entry(3, Appraisal.Like, 30)], [], [Tracked(2, Tracking.Backburner, 20)]);

        Assert.True(profile.Affinity([20]) > 0);
        Assert.True(profile.Affinity([20]) < profile.Affinity([10]) / 2);
        Assert.Equal(0, profile.Aversion([20]));
    }

    [Fact]
    public void TrackedGamesCountAmongTheTagsLikedGamesShareButBackburnerOnesDoNot()
    {
        TasteProfile profile = new(
            [],
            [],
            [Tracked(1, Tracking.Priority, 10), Tracked(2, Tracking.Tracked, 10), Tracked(3, Tracking.Backburner, 30), Tracked(4, Tracking.Backburner, 30), Tracked(5, Tracking.Backburner, 30)]);

        Assert.Equal([10], profile.Favorites(5));
    }

    [Fact]
    public void AGameAppraisedAndTrackedCountsOnlyByItsAppraisal()
    {
        IGameEntry disliked = Tracked(1, Tracking.Priority, 20);
        disliked.Appraisal = Appraisal.Dislike;
        TasteProfile profile = new([Entry(2, Appraisal.Love, 10), disliked], [], [disliked]);

        Assert.True(profile.Aversion([20]) > 0);
        Assert.Equal(0, profile.Affinity([20]));
    }

    [Fact]
    public void TrackedGamesWithoutInformationOrALevelSayNothing()
    {
        IGameEntry untracked = Entry(2, null, 20);
        IGameEntry bare = new GameEntry(3, Mock.Of<IGameActions>()) { SavedTracking = Tracking.Priority };
        TasteProfile profile = new([Entry(1, Appraisal.Love, 10), Entry(3, Appraisal.Like, 30)], [], [untracked, bare]);

        Assert.Equal(0, profile.Affinity([20]));
        Assert.True(profile.Affinity([10]) > 0);
    }

    [Fact]
    public void ATagLeansTowardTheGamesBetterThanTheAverageHaveItAndAwayFromTheWorseOnes()
    {
        TasteProfile profile = new(
            [Entry(1, Appraisal.Favorite, 10), Entry(2, Appraisal.Like, 20), Entry(3, Appraisal.Like, 20), Entry(4, Appraisal.Like, 30)],
            []);

        Assert.True(profile.Affinity([10]) > 0);
        Assert.Equal(0, profile.Aversion([10]));
        Assert.True(profile.Aversion([20]) > 0);
        Assert.Equal(0, profile.Affinity([20]));
        Assert.Equal(0, profile.Affinity([99]));
        Assert.Equal(0, profile.Aversion([99]));
    }

    [Fact]
    public void ATagSeenInOnlyOneGameLeansLessThanTheSameTagSeenInSeveral()
    {
        TasteProfile profile = new(
            [Entry(1, Appraisal.Love, 10), Entry(2, Appraisal.Love, 11), Entry(3, Appraisal.Love, 11), Entry(4, Appraisal.Love, 11), Entry(5, Appraisal.Like, 30), Entry(6, Appraisal.Like, 31)],
            []);

        Assert.True(profile.Affinity([11]) > profile.Affinity([10]));
    }

    [Fact]
    public void OnlyTheFirstFewTagsOfAGameCountAndTheFirstCountMost()
    {
        TasteProfile profile = new(
            [Entry(1, Appraisal.Love, 10, 11, 12, 13, 14, 15), Entry(2, Appraisal.Love, 10, 11, 12, 13, 14, 15), Entry(3, Appraisal.Like, 30)],
            []);

        Assert.True(profile.Affinity([10]) > profile.Affinity([14]));
        Assert.True(profile.Affinity([14]) > 0);
        Assert.Equal(0, profile.Affinity([15]));
    }

    [Fact]
    public void AStrongestListHoldsTheTagsLeaningThatWayMostLeaningFirstAndNeedsTwoGames()
    {
        TasteProfile profile = new(
            [
                Entry(1, Appraisal.Favorite, 10, 11),
                Entry(2, Appraisal.Favorite, 10, 12),
                Entry(3, Appraisal.Favorite, 13),
                Entry(4, Appraisal.Like, 20),
                Entry(5, Appraisal.Like, 30, 31),
                Entry(6, Appraisal.Like, 30, 31),
                Entry(7, Appraisal.Dislike, 40, 41),
                Entry(8, Appraisal.Dislike, 40, 42)
            ],
            []);

        IReadOnlyList<TagLean> liked = profile.Strongest(true, 10);
        IReadOnlyList<TagLean> disliked = profile.Strongest(false, 10);

        Assert.Equal(10, liked[0].TagId);
        Assert.DoesNotContain(liked, x => x.TagId is 11 or 12 or 13 or 40);
        Assert.All(liked, x => Assert.True(x.Weight > 0));
        Assert.Equal(40, disliked[0].TagId);
        Assert.All(disliked, x => Assert.True(x.Weight < 0));
        Assert.DoesNotContain(disliked, x => x.TagId is 41 or 42 or 10);
        Assert.Equal(liked.Select(x => x.Weight).OrderByDescending(x => x), liked.Select(x => x.Weight));
        Assert.Single(profile.Strongest(true, 1));
        Assert.Empty(profile.Strongest(true, 0));
    }

    [Fact]
    public void APinnedTagLeansWhateverTheGamesSayAndIsListedAndFlaggedAsPinned()
    {
        TasteProfile profile = new(
            [Entry(1, Appraisal.Favorite, 10), Entry(2, Appraisal.Favorite, 10), Entry(3, Appraisal.Like, 20), Entry(4, Appraisal.Like, 20)],
            [],
            null,
            new Dictionary<int, bool> { [20] = true, [10] = false, [50] = true, [51] = false });

        Assert.True(profile.Affinity([20]) > 0);
        Assert.Equal(0, profile.Aversion([20]));
        Assert.True(profile.Aversion([10]) > 0);
        Assert.Equal(0, profile.Affinity([10]));
        Assert.True(profile.Affinity([50]) > 0);
        Assert.True(profile.Aversion([51]) > 0);
        Assert.Equal(profile.Affinity([50]), profile.Affinity([20]), 10);
        Assert.Equal([20, 50], profile.Favorites(5).Take(2));
        Assert.Equal([20, 50], profile.Strongest(true, 5).Where(x => x.IsPinned).Select(x => x.TagId).Order());
        Assert.Equal([10, 51], profile.Strongest(false, 5).Where(x => x.IsPinned).Select(x => x.TagId).Order());
        Assert.DoesNotContain(profile.Strongest(true, 5), x => x.TagId == 10);
    }

    [Fact]
    public void AllLikedGamesStillSeparateTheFavoritesFromTheLikes()
    {
        TasteProfile profile = new(
            [Entry(1, Appraisal.Favorite, 10), Entry(2, Appraisal.Favorite, 10), Entry(3, Appraisal.Like, 20), Entry(4, Appraisal.Like, 20)],
            []);

        Assert.True(profile.Affinity([10]) > 0);
        Assert.True(profile.Aversion([20]) > 0);
        Assert.True(profile.Affinity([10]) > profile.Affinity([20]));
    }

    [Fact]
    public void AGameWhoseVerdictIsTheOnlyOneLeansNothing()
    {
        TasteProfile profile = new([Entry(1, Appraisal.Love, 10)], []);

        Assert.Equal(0, profile.Affinity([10]));
        Assert.Equal(0, profile.Aversion([10]));
        Assert.Empty(profile.Favorites(3));
    }

    [Fact]
    public void AnExpelledGameCountsMoreAgainstItsTagsThanADismissedOne()
    {
        IGameEntry[] expelled = [Entry(3, null, 21), Entry(4, null, 21)];
        foreach (IGameEntry game in expelled)
        {
            game.IsDismissalSaved = true;
            game.IsExpelledSaved = true;
        }

        TasteProfile profile = new(
            [Entry(1, Appraisal.Love, 10), Entry(2, Appraisal.Love, 10), Entry(5, Appraisal.Love, 10), Entry(6, Appraisal.Love, 10)],
            [Entry(7, null, 20), Entry(8, null, 20), .. expelled]);

        IReadOnlyList<TagLean> disliked = profile.Strongest(false, 10);

        Assert.Equal([21, 20], disliked.Select(x => x.TagId));
        Assert.True(disliked[0].Weight < disliked[1].Weight);
    }

    private IGameEntry Tracked(uint appId, Tracking tracking, params int[] tagIds)
    {
        IGameEntry entry = Entry(appId, null, tagIds);
        entry.SavedTracking = tracking;
        return entry;
    }

    private IGameEntry Entry(uint appId, Appraisal? appraisal, params int[] tagIds)
        => new GameEntry(appId, Mock.Of<IGameActions>()) { Appraisal = appraisal, Info = new() { AppId = appId, Name = $"Game {appId}", TagIds = tagIds } };
}
