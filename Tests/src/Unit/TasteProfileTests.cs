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
        TasteProfile profile = new([Entry(1, Appraisal.Hate, 20, 40), Entry(2, Appraisal.Dislike, 21, 40)], [Entry(3, null, 22, 40)]);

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
        TasteProfile profile = new([bare, Entry(1, Appraisal.Love, 10)], []);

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

    private IGameEntry Entry(uint appId, Appraisal? appraisal, params int[] tagIds)
        => new GameEntry(appId, Mock.Of<IGameActions>()) { Appraisal = appraisal, Info = new() { AppId = appId, Name = $"Game {appId}", TagIds = tagIds } };
}
